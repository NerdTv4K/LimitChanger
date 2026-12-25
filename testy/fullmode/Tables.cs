using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil;

// Tables "object number = index" with a size written into a mod: a made-up mod with every variant (testy\tables), and Quay Tools.
internal static partial class Program
{
    static readonly uint[] Numbers = { 5, 16383, 16384, 36863, 36864, 49152, 65534, 65535, 65536, 71000, 131072, 200000, 262143 };
    static readonly HashSet<string> IntNumber = new HashSet<string> { "Guard", "NumberToReflection" };

    static Exception Inner(Exception e) { while (e.InnerException != null && (e is TargetInvocationException || e is TypeInitializationException)) e = e.InnerException; return e; }

    // From a copy: the light-mode test writes to the mod folders.
    static Assembly Loaded(string mod, string file) { var to = Path.Combine(root, "loaded", file); if (!File.Exists(to)) File.Copy(Path.Combine(root, "mods", mod, file), to); return Assembly.LoadFrom(to); }

    static void Grow()
    {
        var sample = Loaded("1", "TablesSample.dll");
        foreach (var t in sample.GetTypes().Where(t => t.Namespace == "Grow" && !t.IsNested && t.GetMethod("Works", Any) != null).OrderBy(t => t.Name))
        {
            var m = t.GetMethod("Works", Any); string wrong = null;
            if (m.GetParameters()[0].ParameterType == typeof(ushort)) wrong = "the number is still 16-bit";
            else foreach (var n in Numbers)
                try { if (!(bool)m.Invoke(null, new[] { IntNumber.Contains(t.Name) ? (object)(int)n : n })) { wrong = "wrong answer for " + n; break; } }
                catch (Exception e) { wrong = Inner(e).GetType().Name + " for " + n; break; }
            Check(wrong == null, t.Name + (wrong == null ? "" : ": " + wrong));
        }
    }

    static void Stay()
    {
        var sample = Loaded("1", "TablesSample.dll");
        foreach (var t in sample.GetTypes().Where(t => t.Namespace == "Stay" && !t.IsNested && t.GetMethod("Size", Any) != null).OrderBy(t => t.Name))
        {
            string got; try { got = t.GetMethod("Size", Any).Invoke(null, null) + ""; } catch (Exception e) { got = Inner(e).GetType().Name; }
            Check(got == "65536", t.Name + ": " + got);
        }
        // Every constant of these classes is the same as in the file of the mod.
        using (var before = ModuleDefinition.ReadModule(Path.Combine(root, @"mods\1\TablesSample.dll.lbg_oryginal"))) using (var after = ModuleDefinition.ReadModule(Path.Combine(root, @"mods\1\TablesSample.dll")))
        {
            string Constants(ModuleDefinition m) => string.Join(",", All(m.Types).Where(t => t.FullName.StartsWith("Stay.")).SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions).Where(i => i.Operand is int).Select(i => i.Operand + ""));
            Check(Constants(before) == Constants(after) && Constants(before).Length > 50, "no number in them changed");
        }
        var log = File.ReadAllLines(Path.Combine(root, @"logs\full.log"));
        foreach (var name in new[] { "SharedWithTexture.t", "SavedWhole.t", "SavedByLength.t", "GivenOutside.t" })
            Check(log.Any(l => l.Contains("TablesSample") && l.Contains("possible fixed-size table: " + name)), "the log names " + name);
        foreach (var name in new[] { "HeightMap", "Texture ", "HeightCurve", "Hashed", "Lines", "ByCell", "Flag" })
            Check(!log.Any(l => l.Contains("possible fixed-size table: " + name)), "the log does not name " + name.Trim());
    }

    static void Numbered()
    {
        var t = Loaded("1", "TablesSample.dll").GetType("Patches.ByNumber", true);
        Check(t.GetMethod("Prefix0").GetParameters()[0].ParameterType == typeof(uint), "__0 by value is 32-bit");
        Check(t.GetMethod("Prefix3").GetParameters()[2].ParameterType == typeof(uint), "__3 by value is 32-bit");
        Check(t.GetMethod("PrefixLine").GetParameters()[0].ParameterType == typeof(ushort), "__0 used as the number of a transport line stays 16-bit");
        Check(t.GetMethod("ChangesNumber").GetParameters()[0].ParameterType == typeof(ushort).MakeByRefType(), "ref __0 of an unknown method stays (the game's own type is not known)");
    }

    static void Quay()
    {
        var quay = Loaded("3810565217", "QuayTools.dll");
        byte[] Saved(params int[] numbers) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(1); w.Write(numbers.Length); foreach (var n in numbers) w.Write(n); return m.ToArray(); }
        foreach (var name in new[] { "PedStore", "HideStore" })
        {
            var t = quay.GetType("QuayTools." + name, true); var has = t.GetMethod("Has", Any);
            bool Has(uint n) => (bool)has.Invoke(null, new object[] { n });
            void Try(string what, Func<bool> test) { try { Check(test(), name + ": " + what); } catch (Exception e) { Check(false, name + ": " + what + " - " + Inner(e).GetType().Name); } }
            Try("question about segment 200 000", () => !Has(200000));
            Try("save with segments 7, 65 535, 65 543 and 262 143 is read", () => { t.GetMethod("Load", Any).Invoke(null, new object[] { Saved(7, 65535, 65543, 262143) }); return Has(7) && Has(65535) && Has(65543) && Has(262143); });
            Try("the other number of the pair (number - 65 536) is not touched", () => { t.GetMethod("Load", Any).Invoke(null, new object[] { Saved(65543, 262143) }); return Has(65543) && !Has(7) && !Has(65535); });
        }
        // The patches themselves, with segment 65 543 marked (its lower 16 bits are 7).
        void Patch(string what, Func<bool> test) { try { Check(test(), what); } catch (Exception e) { Check(false, what + " - " + Inner(e).GetType().Name); } }
        object Call(string type, string method, params object[] a) => quay.GetType("QuayTools." + type, true).GetMethod(method, Any).Invoke(null, a);
        for (int k = 0; k < 4; k++)
        {
            string h = "H" + k;
            Patch("HidePropsPatch." + h + ": props hidden on 65 543, drawn on 7", () => { Call("HideStore", "Load", Saved(65543)); return !(bool)Call("HidePropsPatch", h, 65543u) && (bool)Call("HidePropsPatch", h, 7u); });
        }
        var ped = quay.GetType("QuayTools.PedestrianPathPatch", true); ped.GetField("_diag", Any).SetValue(null, 100);
        ((Dictionary<Type, Func<object, int>>)ped.GetField("_getters", Any).GetValue(null))[typeof(string)] = x => 2; // a walking path
        for (int k = 0; k < 16; k++)
        {
            string p = "P" + k, b = "B" + k;
            Patch("PedestrianPathPatch." + p + ", " + b + ": path blocked on 65 543, open on 7", () =>
            {
                Call("PedStore", "Load", Saved(65543));
                return !(bool)Call("PedestrianPathPatch", p, "path", 65543u) && (bool)Call("PedestrianPathPatch", p, "path", 7u) && !(bool)Call("PedestrianPathPatch", b, "path", 65543u, true) && (bool)Call("PedestrianPathPatch", b, "path", 7u, true);
            });
        }
        Patch("SegSnap.Capture(65 543), called by every edit", () => { var s = Call("SegSnap", "Capture", 65543u); return (bool)s.GetType().GetField("Hide").GetValue(s) && (bool)s.GetType().GetField("NoPeds").GetValue(s); });
        Patch("LockStore: direction lock on 65 543 only", () => { Call("LockStore", "SetRaw", 65543u, 1); return (bool)Call("LockStore", "IsLocked", 65543u) && !(bool)Call("LockStore", "IsLocked", 7u); });
        var hide = quay.GetType("QuayTools.HidePropsPatch", true);
        var numbered = quay.GetTypes().SelectMany(x => x.GetMethods(Any | BindingFlags.DeclaredOnly)).SelectMany(m => m.GetParameters()).Where(p => System.Text.RegularExpressions.Regex.IsMatch(p.Name ?? "", @"^__\d+$")).ToList();
        Check(numbered.Count > 0 && numbered.All(p => p.ParameterType != typeof(ushort)), "Harmony parameters __N: " + numbered.Count + ", still 16-bit: " + numbered.Count(p => p.ParameterType == typeof(ushort)));
    }
}
