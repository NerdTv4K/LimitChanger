using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Patch.API;

// FullModeTests.exe <LimityBezGranic.Patch.ipatch> <empty work folder> <camera stand-in FPSCamera.dll> <TablesSample.dll from testy\tables>
// Runs the real patch file the way Patch Loader does, on copies. The same tests run on any released version of the patch.
internal static partial class Program
{
    const string Game = @"F:\SteamLibrary\steamapps\common\Cities_Skylines\Cities_Data\Managed";
    const string Workshop = @"F:\SteamLibrary\steamapps\workshop\content\255710";
    const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int failed;
    static string root;
    static Assembly patch;

    sealed class Paths : IPaths
    {
        public string WorkingPath => root; public string LoaderPath => root; public string ManagedFolderPath => Game;
        public string FilesModsPath => Path.Combine(root, "files"); public string AppDataModsPath => Path.Combine(root, "local");
        public string WorkshopModsPath => Path.Combine(root, "mods"); public string AppDataPath => Path.Combine(root, "data"); public string LogsPath => Path.Combine(root, "logs");
    }
    sealed class Quiet : ILogger { public string Prefix => ""; public void Info(string m) { } public void Error(string m) => Console.WriteLine("  ERR " + m); }

    static void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what); if (!ok) failed++; }

    static int Main(string[] a)
    {
        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
        Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)0xF;
        root = Path.GetFullPath(a[1]);
        foreach (var d in new[] { "files", "local", "mods", "data", "logs", "game" }) Directory.CreateDirectory(Path.Combine(root, d));
        patch = Assembly.LoadFile(Path.GetFullPath(a[0]));
        Copy("2040656402"); Copy("2140418403"); Copy("1312767991"); Copy("3007903394"); Copy("3690061052"); Copy("3810565217");
        var camera = Path.Combine(root, @"mods\3198388677"); Directory.CreateDirectory(camera); File.Copy(a[2], Path.Combine(camera, "FPSCamera.dll"), true);
        if (a.Length > 3) { Directory.CreateDirectory(Path.Combine(root, @"mods\1")); File.Copy(a[3], Path.Combine(root, @"mods\1\TablesSample.dll")); }
        var originals = Directory.GetFiles(Path.Combine(root, "mods"), "*.dll", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllBytes);

        Consent(true);
        Execute("PatchModow"); Execute("PatchGry"); Execute("PatchICities");
        File.Copy(Path.Combine(root, @"logs\LimityBezGranic.Patch.log"), Path.Combine(root, @"logs\full.log"), true);
        // Loaded from a copy, so that the light-mode test can write to the mod folder.
        var loaded = Path.Combine(root, "loaded"); Directory.CreateDirectory(loaded);
        foreach (var f in Directory.GetFiles(Path.Combine(root, @"mods\2140418403"), "*.dll")) File.Copy(f, Path.Combine(loaded, Path.GetFileName(f)), true);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var n = new AssemblyName(e.Name).Name + ".dll";
            foreach (var d in new[] { Path.Combine(root, "game"), loaded, Game, Path.Combine(root, @"mods\2040656402") }) if (File.Exists(Path.Combine(d, n))) return Assembly.LoadFrom(Path.Combine(d, n));
            return null;
        };
        Run("A. Intersection Marking Tool 1.15, entrances above 65 535 (GitHub #17)", Imt);
        Run("A. Intersection Marking Tool: loops over all nodes and segments", ImtLoops);
        Run("B. First Person Camera -> both Transport Lines Managers (GitHub #16)", Camera);
        Run("B. The same with a newer DLL of the same name from another mod", () => CameraTwoMods(originals));
        Run("C. Improved Public Transport 3: waiting people per node", Ipt3);
        Run("D. Tables indexed by object number, made-up mod", Grow);
        Run("D. Same sizes, other meaning: nothing may change", Stay);
        Run("D. Harmony parameters given by number", Numbered);
        Run("D. Quay Tools (3810565217)", Quay);
        Run("Light mode, converted files missing from the list", () => LostList(originals));
        Run("Mod disabled, entry of a deleted local copy left in userGameState.cgs", StaleEntry);
        Console.WriteLine(failed == 0 ? "RESULT: ALL PASSED" : "RESULT: FAILED " + failed);
        return failed;
    }

    static void Run(string name, Action test)
    {
        Console.WriteLine(name);
        try { test(); } catch (Exception e) { Check(false, "exception: " + (e is TargetInvocationException t ? t.InnerException : e)); }
    }

    static void Copy(string id)
    {
        var to = Path.Combine(root, "mods", id); Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(Path.Combine(Workshop, id), "*.dll")) File.Copy(File.Exists(f + ".lbg_oryginal") ? f + ".lbg_oryginal" : f, Path.Combine(to, Path.GetFileName(f)), true);
    }

    static Type T(string name) => patch.GetTypes().First(t => t.Name == name);
    static void Consent(bool yes)
    {
        File.WriteAllText(Path.Combine(root, @"data\LimityBezGranic_zgoda.txt"), yes ? "tak" : "nie");
        T("Stan").GetField("wlaczony", Any).SetValue(null, (bool?)true); T("Stan").GetField("ht", Any).SetValue(null, (bool?)false);
    }
    static void Execute(string name)
    {
        var file = name == "PatchICities" ? "ICities.dll" : "Assembly-CSharp.dll";
        var r = new DefaultAssemblyResolver(); r.AddSearchDirectory(Game);
        using (var asm = AssemblyDefinition.ReadAssembly(Path.Combine(Game, file), new ReaderParameters { AssemblyResolver = r }))
        {
            var done = ((IPatch)Activator.CreateInstance(T(name))).Execute(asm, new Quiet(), Path.GetDirectoryName(patch.Location), new Paths());
            if (name != "PatchModow") done.Write(Path.Combine(root, "game", file));
        }
    }

    static object New(Type t) => FormatterServices.GetUninitializedObject(t);
    static FieldInfo Field(Type t, string name) { for (; t != null; t = t.BaseType) { var f = t.GetField(name, Any | BindingFlags.DeclaredOnly) ?? t.GetField("<" + name + ">k__BackingField", Any | BindingFlags.DeclaredOnly); if (f != null) return f; } throw new MissingFieldException(name); }

    static void Imt()
    {
        var imt = Assembly.LoadFrom(Path.Combine(root, @"loaded\IntersectionMarkingTool.dll"));
        var point = imt.GetType("IMT.Manager.MarkingPoint", true); var kind = point.GetNestedType("PointType");
        MethodInfo M(string n, int count) => point.GetMethods(Any).First(m => m.Name == n && m.IsStatic && m.GetParameters().Length == count);
        var getId = M("GetId", 3); var getEnter = M("GetEnter", 1); var getIndex = M("GetIndex", 1); var getType = M("GetType", 1);
        int Id(uint e, byte i, int t) => (int)getId.Invoke(null, new object[] { e, i, Enum.ToObject(kind, t) });
        int same = 0, all = 0, round = 0, positive = 0; var ids = new HashSet<int>();
        foreach (uint e in new uint[] { 1, 5763, 37925, 65535, 65536, 67333, 71145, 151114, 162076, 212688, 262143 })
            foreach (byte i in new byte[] { 1, 2, 17, 255 }) foreach (int t in new[] { 1, 2, 4, 8 })
            {
                int id = Id(e, i, t); all++; ids.Add(id); if (id > 0) positive++;
                if (e > 65535 || id == (int)e + (i << 16) + (t >> 1 << 24)) same++;
                if (Convert.ToUInt32(getEnter.Invoke(null, new object[] { id })) == e && (byte)getIndex.Invoke(null, new object[] { id }) == i && Convert.ToInt32(getType.Invoke(null, new object[] { id })) == t) round++;
            }
        Check(same == all, "numbers below 65 536 give the original ID (old saves unchanged)");
        Check(round == all && ids.Count == all && positive == all, "entrance, index and type read back from the ID: " + round + "/" + all + ", different IDs " + ids.Count);

        // The mod's own FromId/FromHash (loading a save, pasting) on a junction that has these entrances.
        var marking = New(imt.GetType("IMT.Manager.SegmentMarking", true)); var entranceType = imt.GetType("IMT.Manager.NodeEntrance", true); var pointType = imt.GetType("IMT.Manager.MarkingEnterPoint", true);
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(imt.GetType("IMT.Manager.Entrance", true)));
        Field(marking.GetType(), "RawEntersList").SetValue(marking, list);
        object Entrance(uint id)
        {
            var e = New(entranceType); Field(entranceType, "Id").SetValue(e, id);
            var points = (IDictionary)Activator.CreateInstance(Field(entranceType, "EnterPointsDic").FieldType);
            for (byte i = 1; i < 6; i++) { var p = New(pointType); Field(pointType, "Index").SetValue(p, i); Field(pointType, "Id").SetValue(p, Id(id, i, 1)); points[i] = p; }
            Field(entranceType, "EnterPointsDic").SetValue(e, points); list.Add(e); return e;
        }
        Entrance(5763); Entrance(162076);
        var mapType = imt.GetType("IMT.Utilities.ObjectsMap", true); var fromId = M("FromId", 4);
        uint Found(int id, object map, out byte index)
        {
            var p = new[] { id, marking, map, null }; bool ok = (bool)fromId.Invoke(null, p); index = 0; if (!ok) return 0;
            index = (byte)Field(pointType, "Index").GetValue(p[3]); return Convert.ToUInt32(getEnter.Invoke(null, new[] { Field(pointType, "Id").GetValue(p[3]) }));
        }
        object Map() => Activator.CreateInstance(mapType, false, false);
        Check(Found(Id(5763, 3, 1), Map(), out var i1) == 5763 && i1 == 3, "loading: a point on node 5 763 is found");
        Check(Found(Id(162076, 3, 1), Map(), out var i2) == 162076 && i2 == 3, "loading: a point on node 162 076 is found");
        var paste = Map(); var addNode = mapType.GetMethods(Any).First(m => m.Name == "AddNode");
        addNode.Invoke(paste, new object[] { 212688u, 162076u }); addNode.Invoke(paste, new object[] { 1396u, 5763u });
        Check(Found(Id(212688, 2, 1), paste, out var i3) == 162076 && i3 == 2, "pasting: node 212 688 -> 162 076");
        Check(Found(Id(1396, 2, 1), paste, out var i4) == 5763 && i4 == 2, "pasting: node 1 396 -> 5 763");
        // What 1.0.38 wrote to the save: the plain sum.
        Check(Found(162076 + (3 << 16), Map(), out var i5) == 162076 && i5 == 3, "loading: a point saved by 1.0.38 on node 162 076 is recovered");
        // A line of a missing road stays missing.
        Check(Found(Id(9000, 3, 1), Map(), out _) == 0, "loading: a point on a node that is not there is still not found");
    }

    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> t) => t.SelectMany(x => new[] { x }.Concat(All(x.NestedTypes)));

    static void ImtLoops()
    {
        using (var m = ModuleDefinition.ReadModule(Path.Combine(root, @"mods\2140418403\IntersectionMarkingTool.dll")))
        {
            var left = All(m.Types).Where(t => t.FullName.StartsWith("IMT.")).SelectMany(t => t.Methods).Where(x => x.HasBody)
                .SelectMany(x => x.Body.Instructions.Where(i => i.Operand is int v && (v == 32768 || v == 36864) && i.Previous.OpCode.Code.ToString().StartsWith("Ldloc") && i.Next.OpCode.FlowControl == FlowControl.Cond_Branch).Select(i => x.DeclaringType.Name + "." + x.Name)).Distinct().ToList();
            Check(left.Count == 0, "loops that stop at the game's old numbers: " + left.Count + " " + string.Join(", ", left));
        }
    }

    static void Camera()
    {
        string Sig(MethodReference r) => r.ReturnType.FullName + " " + r.Name + "(" + string.Join(",", r.Parameters.Select(p => p.ParameterType.FullName)) + ")";
        using (var cam = ModuleDefinition.ReadModule(Path.Combine(root, @"mods\3198388677\FPSCamera.dll")))
            foreach (var id in new[] { "1312767991", "3007903394" })
                using (var tlm = ModuleDefinition.ReadModule(Path.Combine(root, "mods", id, "TransportLinesManager.dll")))
                    foreach (var r in cam.GetMemberReferences().OfType<MethodReference>().Where(r => r.DeclaringType.Name == "TLMFacade"))
                    {
                        var type = All(tlm.Types).FirstOrDefault(t => t.FullName == r.DeclaringType.FullName);
                        if (type == null) { Console.WriteLine("  -     " + id + ": has no " + r.DeclaringType.FullName + " (different mod, not called by the camera)"); break; }
                        Check(type.Methods.Any(x => Sig(x) == Sig(r)), id + " (TLM " + tlm.Assembly.Name.Version + "): " + Sig(r));
                    }
    }

    // Both Transport Lines Managers are named TransportLinesManager.dll. The camera was built for a version that is on
    // neither, and the one it does not use has the higher version number (t1a2l's source has carried 1.0.5.0).
    static void CameraTwoMods(Dictionary<string, byte[]> originals)
    {
        var resolver = new DefaultAssemblyResolver(); resolver.AddSearchDirectory(Game); resolver.AddSearchDirectory(Path.Combine(root, @"mods\2040656402"));
        byte[] Edit(byte[] dll, Action<ModuleDefinition> edit) { using (var m = ModuleDefinition.ReadModule(new MemoryStream(dll), new ReaderParameters { AssemblyResolver = resolver })) using (var ms = new MemoryStream()) { edit(m); m.Write(ms); return ms.ToArray(); } }
        string Mod(string id, string file) => Path.Combine(root, "mods", id, file);
        var cam = Mod("3198388677", "FPSCamera.dll"); var used = Mod("3007903394", "TransportLinesManager.dll"); var other = Mod("1312767991", "TransportLinesManager.dll");
        var files = new List<KeyValuePair<string, byte[]>> {
            new KeyValuePair<string, byte[]>(other, File.ReadAllBytes(other)),
            new KeyValuePair<string, byte[]>(used, Edit(File.ReadAllBytes(used), m => m.Assembly.Name.Version = new Version(1, 0, 5, 0))),
            new KeyValuePair<string, byte[]>(cam, Edit(originals[cam], m => m.AssemblyReferences.First(r => r.Name == "TransportLinesManager").Version = new Version(14, 6, 0, 0))) };
        var changed = (Dictionary<string, byte[]>)T("CrossModReferences").GetMethod("Align", Any).Invoke(null, new object[] { files, new List<string>(), new List<string>(), true });
        string call = "not touched";
        if (changed.TryGetValue(cam, out var b)) using (var m = ModuleDefinition.ReadModule(new MemoryStream(b))) call = m.GetMemberReferences().First(r => r.Name == "GetFullStationName").FullName;
        Check(call.Contains("(System.UInt32,System.UInt32,"), "the camera's call follows the mod that has the class: " + call);
    }

    static void Ipt3()
    {
        using (var m = ModuleDefinition.ReadModule(Path.Combine(root, @"mods\3690061052\ImprovedPublicTransport3.dll")))
        {
            var t = m.GetType("StopsAndStations.PassengerCountLimiter");
            var size = t.Methods.First(x => x.IsConstructor && !x.IsStatic).Body.Instructions.First(i => i.OpCode.Code == Code.Newarr).Previous.Operand;
            Check((int)size == 262144, "table of waiting people: " + size + " places, nodes 262144");
            var step = t.Methods.First(x => x.Name == "OnBeforeSimulationFrame").Body.Instructions.Where(i => i.OpCode.Code == Code.Mul && i.Previous.Operand is int).Select(i => (int)i.Previous.Operand).ToList();
            Check(step.Count == 2 && step.All(v => v == 16384), "moving citizens visited in 16 steps of " + string.Join("/", step));
        }
    }

    static void LostList(Dictionary<string, byte[]> originals)
    {
        int converted = originals.Count(o => !File.ReadAllBytes(o.Key).SequenceEqual(o.Value));
        File.WriteAllText(Path.Combine(root, @"data\LimityBezGranic_podmienione.txt"), "");
        Consent(false); Execute("PatchModow");
        var left = originals.Where(o => !File.ReadAllBytes(o.Key).SequenceEqual(o.Value)).Select(o => Path.GetFileName(o.Key)).ToList();
        Check(converted > 0 && left.Count == 0, "converted " + converted + ", still converted after switching to light mode: " + left.Count);
        Check(Directory.GetFiles(Path.Combine(root, "mods"), "*.lbg_oryginal", SearchOption.AllDirectories).Length == 0, "no backups left");
    }

    static void StaleEntry()
    {
        var data = Path.Combine(root, "gamedata"); var skyve = Path.Combine(root, @"mods\2881031511"); Directory.CreateDirectory(data);
        void State(params KeyValuePair<string, bool>[] entries)
        {
            using (var w = new BinaryWriter(File.Create(Path.Combine(data, "userGameState.cgs")), Encoding.UTF8))
            { w.Write("CGSF".Select(c => (byte)c).ToArray()); w.Write((ushort)3); w.Write(0); w.Write(entries.Length); foreach (var e in entries) { w.Write(e.Key); w.Write(e.Value); } }
        }
        KeyValuePair<string, bool> E(string k, bool v) => new KeyValuePair<string, bool>(k, v);
        string Reason() => (string)patch.GetTypes().First(t => t.Name == "StanModa").GetMethod("Powod", Any).Invoke(null, new object[] { data, skyve, "3848143085" });
        State(E("3848143085-123.enabled", false), E("LimityBezGranic1279272626.enabled", true));
        Check(Reason() != null, "Workshop mod off, folder of the local copy gone -> off (" + (Reason() ?? "on") + ")");
        Directory.CreateDirectory(Path.Combine(data, @"Addons\Mods\LimityBezGranic"));
        Check(Reason() == null, "Workshop mod off, local copy on the disk and on -> on");
        State(E("3848143085-123.enabled", true));
        Check(Reason() == null, "Workshop mod on -> on");
        State(); Check(Reason() == null, "no entry -> on, as before");
    }
}
