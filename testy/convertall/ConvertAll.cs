using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

// ConvertAll.exe convert <output folder> [folder filter]   - converts every mod on the disk with this version of the converter
// ConvertAll.exe diff <output A> <output B>                 - lists every method, field and constant that differs
internal static class ConvertAll
{
    const string Game = @"F:\SteamLibrary\steamapps\common\Cities_Skylines\Cities_Data\Managed";
    static readonly string[] Roots = {
        @"F:\SteamLibrary\steamapps\workshop\content\255710",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Colossal Order\Cities_Skylines\Addons\Mods") };

    static int Main(string[] a)
    {
        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
        Console.OutputEncoding = Encoding.UTF8;
        if (a[0] == "numbered") return Numbered();
        return a[0] == "diff" ? Diff(a[1], a[2]) : Convert(a[1], a.Length > 2 ? a[2] : null);
    }

    // The same steps and the same file filter as PatchModow in patcher\Latki.cs.
    static int Convert(string output, string filter)
    {
        var resolver = new DefaultAssemblyResolver(); resolver.AddSearchDirectory(Game);
        var rp = new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate };
        var game = ModuleDefinition.ReadModule(Path.Combine(Game, "Assembly-CSharp.dll"), rp);
        var ic = ModuleDefinition.ReadModule(Path.Combine(Game, "ICities.dll"), rp);
        var g = Obiekty.AnalizujGre(game, ic);
        var keys = new HashSet<string>(g.SlotyId().Where(x => x != AnalizaId.Korzen));
        PrzerobkaModu.NowaAnaliza = Obiekty.NowaAnaliza;
        PrzerobkaModu.NazwyLatek = Obiekty.NazwyParametrow(g, game, ic);
        PrzerobkaModu.NazwyZwrotowLatek = Obiekty.NazwyZwrotow(g, game, ic);
        PrzerobkaModu.TypyLatek = new HashSet<string>(Obiekty.Typy);
        var roots = filter != null && Directory.Exists(filter) ? new[] { filter } : Roots;
        foreach (var r in roots) PrzerobkaModu.FolderyModow.Add(r);
        if (roots != Roots) { filter = null; PrzerobkaModu.FolderyModow.AddRange(Roots); }
        var compared = typeof(PrzerobkaModu).Assembly.GetType("FixedTables")?.GetField("Compared"); compared?.SetValue(null, new List<string>());
        var all = new List<KeyValuePair<string, byte[]>>(); var report = new List<string>(); var times = new List<string>();
        var total = Stopwatch.StartNew(); long convert = 0;
        foreach (var root in roots)
            foreach (var folder in Directory.GetDirectories(root))
            {
                if (filter != null && !folder.Contains(filter)) continue;
                var files = Directory.GetFiles(folder, "*.dll").Where(f => { var n = Path.GetFileName(f); return !(n.StartsWith("0Harmony") || n.StartsWith("CitiesHarmony") || n.StartsWith("Mono.") || n.StartsWith("System.")); })
                    .Select(f => new KeyValuePair<string, byte[]>(f, File.ReadAllBytes(File.Exists(f + ".lbg_oryginal") ? f + ".lbg_oryginal" : f))).ToList();
                if (files.Count == 0) continue;
                var w = Stopwatch.StartNew();
                var done = PrzerobkaModu.PrzerobWiele(files, folder, Game, keys, new HashSet<string>(g.PodwojneUzyte));
                convert += w.ElapsedMilliseconds; times.Add(w.ElapsedMilliseconds.ToString().PadLeft(7) + " ms  " + folder);
                foreach (var f in files)
                {
                    done.TryGetValue(f.Key, out var d);
                    all.Add(new KeyValuePair<string, byte[]>(f.Key, d?.Bajty ?? f.Value));
                    if (d == null) continue;
                    report.Add("## " + f.Key + (d.Bajty == null ? "  (not changed)" : ""));
                    report.AddRange(d.Raport.Select(x => "   " + x)); report.AddRange(d.Bledy.Select(x => "   ! " + x));
                }
            }
        var mismatches = new List<string>();
        var changed = CrossModReferences.Align(all, new List<string>(), mismatches);
        foreach (var f in all)
        {
            var to = Path.Combine(output, Path.GetFileName(Path.GetDirectoryName(f.Key))); Directory.CreateDirectory(to);
            File.WriteAllBytes(Path.Combine(to, Path.GetFileName(f.Key)), changed.TryGetValue(f.Key, out var b) ? b : f.Value);
        }
        File.WriteAllLines(Path.Combine(output, "report.txt"), report.ToArray());
        if (compared != null) File.WriteAllLines(Path.Combine(output, "compared.txt"), ((List<string>)compared.GetValue(null)).ToArray());
        File.WriteAllLines(Path.Combine(output, "mismatches.txt"), mismatches.ToArray());
        File.WriteAllLines(Path.Combine(output, "times.txt"), times.OrderByDescending(x => x).ToArray());
        Console.WriteLine("DLLs " + all.Count + ", conversion " + convert + " ms, everything " + total.ElapsedMilliseconds + " ms, processor " + (long)Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds + " ms");
        return 0;
    }

    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> t) => t.SelectMany(x => new[] { x }.Concat(All(x.NestedTypes)));
    static string Text(Instruction i, Dictionary<Instruction, int> at) => i.OpCode.Code + " " + (i.Operand is Instruction t ? "->" + at[t] : i.Operand is Instruction[] ts ? "->" + string.Join(",", ts.Select(x => at[x])) :
        i.Operand is VariableDefinition v ? "V" + v.Index : i.Operand is ParameterDefinition p ? "P" + p.Index : i.Operand + "");
    static List<string> Lines(MethodDefinition m)
    {
        var l = new List<string>(); if (!m.HasBody) return l;
        l.AddRange(m.Body.Variables.Select(v => "local " + v.Index + " " + v.VariableType.FullName));
        var at = new Dictionary<Instruction, int>(); foreach (var i in m.Body.Instructions) at[i] = at.Count;
        l.AddRange(m.Body.Instructions.Select(i => Text(i, at)));
        return l;
    }

    // Every ushort Harmony parameter given by number (__0, __1...) in the mods on the disk.
    static int Numbered()
    {
        foreach (var f in Roots.SelectMany(r => Directory.GetFiles(r, "*.dll", SearchOption.AllDirectories)))
            try
            {
                using (var m = ModuleDefinition.ReadModule(new MemoryStream(File.ReadAllBytes(File.Exists(f + ".lbg_oryginal") ? f + ".lbg_oryginal" : f))))
                    foreach (var x in All(m.Types).SelectMany(t => t.Methods))
                        foreach (var p in x.Parameters.Where(p => p.ParameterType.GetElementType().Name == "UInt16" && System.Text.RegularExpressions.Regex.IsMatch(p.Name ?? "", "^__[0-9]+$")))
                            Console.WriteLine(f + "  " + x.FullName + "  " + p.Name + "  " + string.Join(" ", x.CustomAttributes.Concat(x.DeclaringType.CustomAttributes).Select(c => c.AttributeType.Name + "(" + string.Join(",", c.ConstructorArguments.Select(q => q.Value + "")) + ")")));
            }
            catch (Exception e) { Console.WriteLine("? " + f + " " + e.Message); }
        return 0;
    }

    static int Diff(string a, string b)
    {
        int dlls = 0;
        foreach (var fb in Directory.GetFiles(b, "*.dll", SearchOption.AllDirectories).OrderBy(x => x))
        {
            var rel = fb.Substring(b.TrimEnd('\\').Length + 1); var fa = Path.Combine(a, rel);
            if (!File.Exists(fa)) { Console.WriteLine("## " + rel + "  only in B"); continue; }
            var o = new List<string>();
            using (var x = ModuleDefinition.ReadModule(fa)) using (var y = ModuleDefinition.ReadModule(fb))
            {
                var tx = All(x.Types).ToList(); var ty = All(y.Types).ToList();
                for (int t = 0; t < tx.Count && t < ty.Count; t++)
                {
                    for (int f = 0; f < tx[t].Fields.Count; f++) if (tx[t].Fields[f].FieldType.FullName != ty[t].Fields[f].FieldType.FullName) o.Add("   field " + tx[t].FullName + "." + tx[t].Fields[f].Name + ": " + tx[t].Fields[f].FieldType.FullName + " -> " + ty[t].Fields[f].FieldType.FullName);
                    for (int m = 0; m < tx[t].Methods.Count; m++)
                    {
                        var p = tx[t].Methods[m]; var q = ty[t].Methods[m]; var inside = new List<string>();
                        if (p.FullName != q.FullName) inside.Add("signature " + p.FullName + "  ->  " + q.FullName);
                        var lp = Lines(p); var lq = Lines(q);
                        if (lp.Count != lq.Count) inside.Add("length " + lp.Count + " -> " + lq.Count);
                        for (int k = 0; k < lp.Count && k < lq.Count; k++) if (lp[k] != lq[k]) inside.Add(lp[k] + "  ->  " + lq[k]);
                        if (inside.Count > 0) { o.Add("   " + tx[t].FullName + "::" + p.Name); o.AddRange(inside.Select(z => "        " + z)); }
                    }
                }
            }
            if (o.Count > 0) { dlls++; Console.WriteLine("## " + rel); o.ForEach(Console.WriteLine); }
        }
        Console.WriteLine("DLLs that differ: " + dlls);
        return 0;
    }
}
