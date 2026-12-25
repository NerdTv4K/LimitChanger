using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// GitHub #16 (24.12.2026): every mod is converted on its own, so a call from one mod into another could end up with different
// widths on both sides. Transport Lines Manager got GetFullStationName(uint, uint, …), First Person Camera - Continued still
// asked for (uint, ushort, …) and the game threw MissingMethodException on every frame.
// Runs once, after all mods are converted: each reference to another mod is compared with what that mod really has now.
public static class CrossModReferences
{
    private sealed class Dll { public string Path; public byte[] Bytes; public ModuleDefinition Module; public Dictionary<string, TypeDefinition> Types; }

    // files: final bytes of every mod DLL (converted or untouched). Returns only the DLLs that had to change.
    // Mismatch lists what is still broken afterwards (ref/array/generic parameters, which cannot be fixed in the caller).
    public static Dictionary<string, byte[]> Align(IEnumerable<KeyValuePair<string, byte[]>> files, List<string> report, List<string> mismatch, bool fix = true)
    {
        var changed = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var resolver = new QuietResolver();
        var all = new List<Dll>();
        foreach (var f in files)
        {
            try { all.Add(new Dll { Path = f.Key, Bytes = f.Value, Module = Read(f.Value, resolver, ReadingMode.Deferred) }); }
            catch { } // not a .NET DLL
        }
        var byName = all.Where(d => d.Module.Assembly != null).GroupBy(d => d.Module.Assembly.Name.Name).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var caller in all)
        {
            var targets = new Dictionary<string, List<Dll>>();
            foreach (var r in caller.Module.AssemblyReferences)
                if (byName.TryGetValue(r.Name, out var found))
                    // Several DLLs of one name on the disk: the version the caller was built for first, then from the newest.
                    // Which one is asked is decided in Wrong: the first that has the class. Two different mods can share a DLL
                    // name (Transport Lines Manager by Klyte45 and by t1a2l), and the newest may be the one that is not called.
                    targets[r.Name] = found.OrderByDescending(d => d.Module.Assembly.Name.Version == r.Version).ThenByDescending(d => d.Module.Assembly.Name.Version).ToList();
            if (targets.Count == 0) continue;
            if (!caller.Module.GetMemberReferences().Any(m => Wrong(m, targets) != null)) continue;
            // Something does not match: read this DLL whole and repair the references its code uses.
            var module = Read(caller.Bytes, resolver, ReadingMode.Immediate);
            int n = 0;
            foreach (var method in AnalizaId.Wszystkie(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList())
                foreach (var i in method.Body.Instructions.ToList())
                {
                    var member = i.Operand is GenericInstanceMethod g ? g.ElementMethod : i.Operand as MemberReference;
                    if (member == null) continue;
                    // The reference object is shared by all calls, so the narrowing after each call is decided by the caller's own type.
                    if (narrowed.TryGetValue(member, out var wasShort)) { if (wasShort) Narrow(method, i); continue; }
                    var target = Wrong(member, targets);
                    if (target == null) continue;
                    if (!fix || !Fixable(member, target, i)) { mismatch.Add(Path.GetFileName(caller.Path) + ": " + member.FullName + " -> " + target.FullName); continue; }
                    bool shortResult = Apply(member, target, module);
                    narrowed[member] = shortResult;
                    if (shortResult) Narrow(method, i);
                    report.Add(Path.GetFileName(caller.Path) + " -> " + target.FullName);
                    n++;
                }
            narrowed.Clear();
            if (n == 0) continue;
            using (var ms = new MemoryStream()) { module.Write(ms); changed[caller.Path] = ms.ToArray(); }
        }
        return changed;
    }

    private static readonly Dictionary<MemberReference, bool> narrowed = new Dictionary<MemberReference, bool>();

    private static ModuleDefinition Read(byte[] b, IAssemblyResolver r, ReadingMode mode) =>
        ModuleDefinition.ReadModule(new MemoryStream(b), new ReaderParameters { AssemblyResolver = r, ReadingMode = mode });

    private static Dictionary<string, TypeDefinition> Types(Dll dll) =>
        dll.Types ?? (dll.Types = AnalizaId.Wszystkie(dll.Module.Types).GroupBy(t => t.FullName).ToDictionary(x => x.Key, x => x.First()));

    // null = the reference is fine (or not ours to judge); otherwise the member it should point to.
    private static MemberReference Wrong(MemberReference m, Dictionary<string, List<Dll>> targets)
    {
        var declaring = m.DeclaringType is GenericInstanceType g ? g.ElementType : m.DeclaringType;
        if (declaring == null || m is MethodDefinition || m is FieldDefinition) return null;
        if (!(declaring.Scope is AssemblyNameReference scope) || !targets.TryGetValue(scope.Name, out var dlls)) return null;
        var dll = dlls.FirstOrDefault(d => Types(d).ContainsKey(declaring.FullName));
        if (dll == null) return null;
        for (string name = declaring.FullName; name != null && dll.Types.TryGetValue(name, out var type); name = (type.BaseType is GenericInstanceType b ? b.ElementType : type.BaseType)?.FullName)
        {
            if (m is MethodReference mr)
            {
                var same = type.Methods.Where(x => x.Name == mr.Name && x.Parameters.Count == mr.Parameters.Count && x.GenericParameters.Count == mr.GenericParameters.Count && Loose(Signature(x)) == Loose(Signature(mr))).ToList();
                if (same.Any(x => Signature(x) == Signature(mr))) return null;
                if (same.Count == 1) return same[0];
                if (same.Count > 1) return null; // several candidates – leave it to the runtime
            }
            else if (m is FieldReference fr)
            {
                var f = type.Fields.FirstOrDefault(x => x.Name == fr.Name && Loose(x.FieldType.FullName) == Loose(fr.FieldType.FullName));
                if (f != null) return f.FieldType.FullName == fr.FieldType.FullName ? null : f;
            }
        }
        return null;
    }

    private static string Signature(MethodReference m) => m.ReturnType.FullName + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName).ToArray()) + ")";
    private static string Loose(string s) => s.Replace("System.UInt32", "System.UInt16");
    private static bool Plain(TypeReference a, TypeReference b) => a.FullName == b.FullName || IsId(a) && IsId(b);
    private static bool IsId(TypeReference t) => t.MetadataType == MetadataType.UInt16 || t.MetadataType == MetadataType.UInt32;

    private static bool Fixable(MemberReference m, MemberReference target, Instruction i)
    {
        if (m is MethodReference mr && target is MethodReference tr)
            return Plain(mr.ReturnType, tr.ReturnType) && Enumerable.Range(0, mr.Parameters.Count).All(k => Plain(mr.Parameters[k].ParameterType, tr.Parameters[k].ParameterType))
                   && (i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt || i.OpCode.Code == Code.Newobj);
        return m is FieldReference fr && target is FieldReference tf && Plain(fr.FieldType, tf.FieldType) && i.OpCode.Code != Code.Ldflda && i.OpCode.Code != Code.Ldsflda && i.OpCode.Code != Code.Ldtoken;
    }

    // Returns true when the caller expects 16 bits and now gets 32.
    private static bool Apply(MemberReference m, MemberReference target, ModuleDefinition module)
    {
        TypeReference Id(TypeReference t) => t.MetadataType == MetadataType.UInt32 ? module.TypeSystem.UInt32 : module.TypeSystem.UInt16;
        if (m is FieldReference fr)
        {
            var t = ((FieldReference)target).FieldType;
            bool w = fr.FieldType.MetadataType == MetadataType.UInt16;
            fr.FieldType = Id(t);
            return w;
        }
        var mr = (MethodReference)m; var tr = (MethodReference)target;
        for (int k = 0; k < mr.Parameters.Count; k++)
            if (mr.Parameters[k].ParameterType.FullName != tr.Parameters[k].ParameterType.FullName) mr.Parameters[k].ParameterType = Id(tr.Parameters[k].ParameterType);
        if (mr.ReturnType.FullName == tr.ReturnType.FullName) return false;
        bool wide = mr.ReturnType.MetadataType == MetadataType.UInt16;
        mr.ReturnType = Id(tr.ReturnType);
        return wide;
    }

    private static void Narrow(MethodDefinition method, Instruction i)
    {
        var c = i.OpCode.Code;
        if (c == Code.Stfld || c == Code.Stsfld) return;
        method.Body.GetILProcessor().InsertAfter(i, Instruction.Create(OpCodes.Conv_U2));
    }

    // Other DLLs are never needed here; types are compared by name.
    private sealed class QuietResolver : IAssemblyResolver
    {
        public AssemblyDefinition Resolve(AssemblyNameReference name) => null;
        public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters) => null;
        public void Dispose() { }
    }
}
