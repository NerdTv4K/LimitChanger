using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// General rule for tables "object number = index" with a size written into the mod (new bool[65536], new Data[36864]...).
// In full mode numbers go up to 262 143, so such a table ends with "Array index is out of range".
// The size alone decides nothing: a table is made larger only when somebody reaches into it with a value that AnalizaId
// knows to be a number of a game object. Textures, height maps, hash tables and masks have the same sizes and stay as they are.
//
// 1. Every method is interpreted once: which values may be a number, a table or a constant, and where they go.
// 2. The answers are joined over fields, parameters and returned values of all DLLs of the mod.
// 3. A table with a proven index and a size equal to an old range of the game gets the new range, together with
//    the loops, limits and Array.Clear calls that belong to it. Everything doubtful is only written to the log.
public sealed class FixedTables
{
    private const int NewRange = PrzerobkaModu.LimitObiektow;
    // Old ranges of the game (and of mods that raised them to the 16-bit maximum).
    private static readonly int[] OldRanges = { 65536, 65535, 49152, 36864, 32768, 16384 };

    // value = number * N / D, O: 0 exact, 1 with a small constant added, 2 with something unknown added, 3 unknown and then scaled
    private struct Scale : IEquatable<Scale>
    {
        public int N, D, O;
        public Scale(int n, int d, int o) { int g = Gcd(n, d); N = n / g; D = d / g; O = o; }
        private static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a == 0 ? 1 : a; }
        public Scale Then(Scale o) => new Scale(N * o.N, D * o.D, O == 2 && (o.N != 1 || o.D != 1) ? 3 : Math.Max(O, o.O));
        public bool Small => N <= 64 && D <= 64;
        public bool Sure => O < 2 || (O == 2 && N > 1 && D == 1); // number * 2 + end of the segment
        public bool Equals(Scale o) => N == o.N && D == o.D && O == o.O;
        public override bool Equals(object o) => o is Scale s && Equals(s);
        public override int GetHashCode() => N * 4096 + D * 8 + O;
        public override string ToString() => (N == 1 ? "number" : "number*" + N) + (D == 1 ? "" : "/" + D);
    }
    private static readonly Scale One = new Scale(1, 1, 0);

    // Origins of a value. A token is an Instruction (constant, new table, result of a calculation), a string (field, parameter,
    // returned value - the same keys as in AnalizaId) or an Element (what lies in a table of tables).
    private sealed class Val
    {
        public static readonly Val None = new Val(new Dictionary<object, HashSet<Scale>>());
        public readonly Dictionary<object, HashSet<Scale>> T;
        private Val(Dictionary<object, HashSet<Scale>> t) { T = t; }
        public static Val Of(params object[] tokens) => Of((IEnumerable<object>)tokens);
        public static Val Of(IEnumerable<object> tokens)
        {
            var d = new Dictionary<object, HashSet<Scale>>();
            foreach (var t in tokens) d[t] = new HashSet<Scale> { One };
            return d.Count == 0 ? None : new Val(d);
        }
        public Val With(Val o)
        {
            if (ReferenceEquals(o, this) || o.T.Count == 0) return this;
            if (T.Count == 0) return o;
            bool more = false;
            foreach (var kv in o.T) if (!T.TryGetValue(kv.Key, out var s) || !kv.Value.IsSubsetOf(s)) { more = true; break; }
            if (!more) return this;
            var d = new Dictionary<object, HashSet<Scale>>(T);
            foreach (var kv in o.T) d[kv.Key] = d.TryGetValue(kv.Key, out var s) ? new HashSet<Scale>(s.Concat(kv.Value)) : kv.Value;
            return new Val(d);
        }
        public Val Scaled(Scale by)
        {
            var d = new Dictionary<object, HashSet<Scale>>();
            foreach (var kv in T)
            {
                var s = new HashSet<Scale>(kv.Value.Select(x => x.Then(by)).Where(x => x.Small));
                if (s.Count > 0 && s.Count < 8) d[kv.Key] = s;
            }
            return d.Count == 0 ? None : new Val(d);
        }
        public Val Plain() => Of(Exact());
        public IEnumerable<object> Exact() => T.Where(k => k.Value.Any(s => s.N == 1 && s.D == 1 && s.O < 2)).Select(k => k.Key);
    }

    private sealed class Element
    {
        public readonly object Of;
        public Element(object of) { Of = of; }
        public override bool Equals(object o) => o is Element e && e.Of.Equals(Of);
        public override int GetHashCode() => Of.GetHashCode() * 31 + 7;
        public int Depth => Of is Element e ? e.Depth + 1 : 1;
    }

    private sealed class Table { public Instruction At; public MethodDefinition In; public Val[] Size; public string Kind; }
    private sealed class Access { public object Of; public Val Index; public int Dim; public MethodDefinition In; public Instruction At; }
    private sealed class Compare { public Instruction At; public Val A, B; public bool Order; public MethodDefinition In; }
    private sealed class Call { public MethodDefinition In; public Val[] Args; }
    private sealed class Sink { public string Kind; public object What; public int Dim; public Val Other; public bool Order; public MethodDefinition In; }

    private readonly AnalizaId a;
    private readonly List<ModuleDefinition> mods;
    private readonly HashSet<string> own;
    private readonly Dictionary<Instruction, Table> tables = new Dictionary<Instruction, Table>();
    private readonly List<Access> accesses = new List<Access>();
    private readonly List<Compare> compares = new List<Compare>();
    private readonly Dictionary<string, List<Call>> calls = new Dictionary<string, List<Call>>();
    private readonly Dictionary<object, Dictionary<object, HashSet<Scale>>> into = new Dictionary<object, Dictionary<object, HashSet<Scale>>>();
    private readonly List<KeyValuePair<Val, Val>> elementStores = new List<KeyValuePair<Val, Val>>();
    private readonly List<KeyValuePair<Val, Val>> copies = new List<KeyValuePair<Val, Val>>();
    private readonly Dictionary<object, List<Sink>> sinks = new Dictionary<object, List<Sink>>();
    private readonly List<KeyValuePair<object, string>> escapes = new List<KeyValuePair<object, string>>();
    private readonly HashSet<object> used = new HashSet<object>();
    private readonly Dictionary<string, KeyValuePair<MethodDefinition, int>> parameterOf = new Dictionary<string, KeyValuePair<MethodDefinition, int>>();
    private readonly Dictionary<Instruction, Val> boxes = new Dictionary<Instruction, Val>();

    private readonly Dictionary<Instruction, int> newValues = new Dictionary<Instruction, int>();
    private readonly Dictionary<Instruction, int> before = new Dictionary<Instruction, int>(); // constants as the author wrote them
    private readonly HashSet<Instruction> newBoxes = new HashSet<Instruction>();
    private readonly Dictionary<Instruction, ModuleDefinition> moduleOf = new Dictionary<Instruction, ModuleDefinition>();
    private readonly Dictionary<ModuleDefinition, List<KeyValuePair<HashSet<Instruction>, string>>> changedTables = new Dictionary<ModuleDefinition, List<KeyValuePair<HashSet<Instruction>, string>>>();
    private readonly Dictionary<ModuleDefinition, List<KeyValuePair<HashSet<Instruction>, string>>> doubtful = new Dictionary<ModuleDefinition, List<KeyValuePair<HashSet<Instruction>, string>>>();

    public FixedTables(AnalizaId a, IEnumerable<ModuleDefinition> modules)
    {
        this.a = a; mods = modules.ToList();
        own = new HashSet<string>(mods.Where(m => m.Assembly != null).Select(m => m.Assembly.Name.Name));
    }

    private static int? Constant(Instruction i)
    {
        switch (i.OpCode.Code)
        {
            case Code.Ldc_I4_0: return 0; case Code.Ldc_I4_1: return 1; case Code.Ldc_I4_2: return 2; case Code.Ldc_I4_3: return 3;
            case Code.Ldc_I4_4: return 4; case Code.Ldc_I4_5: return 5; case Code.Ldc_I4_6: return 6; case Code.Ldc_I4_7: return 7;
            case Code.Ldc_I4_8: return 8; case Code.Ldc_I4_M1: return -1; case Code.Ldc_I4_S: return (sbyte)i.Operand; case Code.Ldc_I4: return (int)i.Operand;
        }
        return null;
    }

    private static int? Constant(Val v)
    {
        if (v.T.Count != 1) return null;
        var one = v.T.First();
        return one.Key is Instruction i && one.Value.Contains(One) ? Constant(i) : null;
    }

    // New size for an old one, when the index is number * N / D. 0 = the size is not an old range.
    private static int NewSize(int size, Scale s)
    {
        foreach (var r in OldRanges)
            if ((r != 65535 || (s.N == 1 && s.D == 1)) && (long)size * s.D == (long)r * s.N) return (int)((long)NewRange * s.N / s.D);
        return 0;
    }
    private static bool Candidate(int v)
    {
        if (v < 256) return false;
        foreach (var r in OldRanges) for (int n = 1; n <= 8; n++) if (v == r * n || (v == r / 32 || v == r / 64 || v == r / 8)) return true;
        return false;
    }

    public static bool Worth(ModuleDefinition mod)
    {
        string n = mod.Assembly?.Name.Name ?? "";
        if (n.StartsWith("LimityBezGranic") || n.StartsWith("Watki")) return false; // our own mods look for these numbers in the game
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods)
                if (m.HasBody)
                    foreach (var i in m.Body.Instructions)
                        if (i.OpCode.Code == Code.Ldc_I4 && Candidate((int)i.Operand)) return true;
        return false;
    }

    // ---------- 1. one method ----------
    private sealed class State
    {
        public List<Val> S = new List<Val>(); public Val[] L;
        public State Copy() => new State { S = new List<Val>(S), L = (Val[])L.Clone() };
        public Val Pop() { if (S.Count == 0) return Val.None; var v = S[S.Count - 1]; S.RemoveAt(S.Count - 1); return v; }
        public bool Join(State o)
        {
            bool more = false;
            for (int i = 0; i < S.Count && i < o.S.Count; i++) { var v = S[i].With(o.S[i]); if (!ReferenceEquals(v, S[i])) { S[i] = v; more = true; } }
            for (int i = 0; i < L.Length; i++) { var v = L[i].With(o.L[i]); if (!ReferenceEquals(v, L[i])) { L[i] = v; more = true; } }
            return more;
        }
    }

    private MethodDefinition method; private bool record; private HashSet<int> byAddress; private Dictionary<object, bool> keep = new Dictionary<object, bool>();

    private void Interpret(MethodDefinition m)
    {
        method = m; record = false;
        var ins = m.Body.Instructions;
        if (ins.Count == 0) return;
        byAddress = new HashSet<int>(ins.Where(i => i.OpCode.Code == Code.Ldloca || i.OpCode.Code == Code.Ldloca_S).Select(i => ((VariableDefinition)i.Operand).Index));
        var heads = new HashSet<Instruction> { ins[0] };
        foreach (var i in ins)
        {
            if (i.Operand is Instruction t) { heads.Add(t); if (i.Next != null) heads.Add(i.Next); }
            else if (i.Operand is Instruction[] ts) { foreach (var x in ts) heads.Add(x); if (i.Next != null) heads.Add(i.Next); }
        }
        foreach (var h in m.Body.ExceptionHandlers) { heads.Add(h.HandlerStart); if (h.FilterStart != null) heads.Add(h.FilterStart); }
        var states = new Dictionary<Instruction, State>(); var queue = new Queue<Instruction>(); var waiting = new HashSet<Instruction>();
        Func<State> empty = () => new State { L = Enumerable.Repeat(Val.None, m.Body.Variables.Count).ToArray() };
        Action<Instruction, State> go = (to, s) =>
        {
            if (to == null) return;
            if (!states.TryGetValue(to, out var old)) states[to] = s.Copy(); else if (!old.Join(s)) return;
            if (waiting.Add(to)) queue.Enqueue(to);
        };
        go(ins[0], empty());
        Action<Instruction, bool> block = (head, follow) =>
        {
            var s = states[head].Copy();
            for (var i = head; i != null; i = i.Next)
            {
                if (i != head && heads.Contains(i)) { if (follow) go(i, s); return; }
                // What a protected block stored may be read in its handler.
                if (follow && m.Body.HasExceptionHandlers && (i == head || i.OpCode.Name.StartsWith("stloc")))
                    foreach (var h in m.Body.ExceptionHandlers)
                        if (i.Offset >= h.TryStart.Offset && (h.TryEnd == null || i.Offset < h.TryEnd.Offset))
                        {
                            var e = new State { L = s.L }; if (h.HandlerType == ExceptionHandlerType.Catch || h.HandlerType == ExceptionHandlerType.Filter) e.S.Add(Val.None);
                            go(h.HandlerStart, e); if (h.FilterStart != null) go(h.FilterStart, e);
                        }
                Step(i, s);
                var fc = i.OpCode.FlowControl;
                if (i.Operand is Instruction to) { if (follow) { if (i.OpCode.Code == Code.Leave || i.OpCode.Code == Code.Leave_S) s.S.Clear(); go(to, s); } }
                else if (i.Operand is Instruction[] tos) { if (follow) foreach (var x in tos) go(x, s); }
                if (fc == FlowControl.Branch || fc == FlowControl.Return || fc == FlowControl.Throw) return;
            }
        };
        int limit = 200 + heads.Count * 40;
        while (queue.Count > 0 && limit-- > 0) { var h = queue.Dequeue(); waiting.Remove(h); block(h, true); }
        if (limit <= 0) throw new InvalidOperationException("no end in " + m.FullName);
        record = true;
        foreach (var h in heads) if (states.ContainsKey(h)) block(h, false);
    }

    private void Flow(Val v, object slot)
    {
        if (!record || slot == null || v.T.Count == 0) return;
        if (!into.TryGetValue(slot, out var d)) into[slot] = d = new Dictionary<object, HashSet<Scale>>();
        foreach (var kv in v.T)
        {
            if (kv.Key.Equals(slot)) continue;
            if (d.TryGetValue(kv.Key, out var s)) s.UnionWith(kv.Value); else d[kv.Key] = new HashSet<Scale>(kv.Value);
        }
    }

    private void Use(Val v, Sink s)
    {
        if (!record) return;
        s.In = method;
        foreach (var kv in v.T)
        {
            if (kv.Key is Instruction i && !(i.OpCode.Code == Code.Ldc_I4 && Candidate((int)i.Operand))) continue;
            if (kv.Key is Element) continue;
            if (!sinks.TryGetValue(kv.Key, out var l)) sinks[kv.Key] = l = new List<Sink>();
            l.Add(s);
        }
    }

    private void Reach(Val table, Val index, int dim, Instruction at)
    {
        if (!record || table.T.Count == 0) return;
        foreach (var t in table.Exact()) accesses.Add(new Access { Of = t, Index = index, Dim = dim, In = method, At = at });
    }

    private void Escape(Val v, string how) { if (record) foreach (var t in v.T.Keys) if (!(t is Instruction i) || IsNew(i)) escapes.Add(new KeyValuePair<object, string>(t, how)); }
    private static bool IsNew(Instruction i) => i.OpCode.Code == Code.Newarr || i.OpCode.Code == Code.Newobj || i.OpCode.Code == Code.Call;

    private Val Result(Instruction i, params object[] more)
    {
        IEnumerable<object> t = new object[] { i }.Concat(more.Where(x => x != null));
        if (a.Pushed != null && a.Pushed.TryGetValue(i, out var s)) t = t.Concat(s.Cast<object>());
        return Val.Of(t);
    }

    // Object lists and strings cannot hold a table or a number that we follow: fewer tokens, less work.
    private static bool Followed(TypeReference t)
    {
        if (t is ByReferenceType b) t = b.ElementType;
        if (t is ArrayType || t is GenericParameter) return true;
        switch (t.MetadataType)
        {
            case MetadataType.Int16: case MetadataType.UInt16: case MetadataType.Int32: case MetadataType.UInt32: case MetadataType.Int64: case MetadataType.UInt64:
            case MetadataType.Object: case MetadataType.IntPtr: case MetadataType.UIntPtr: return true;
        }
        return t.Name == "Array" || t.Name == "BitArray" || t.Name.StartsWith("IEnumerable") || t.Name.StartsWith("IList") || t.Name.StartsWith("ICollection");
    }

    private string Local(VariableDefinition v) => AnalizaId.Ushort(v.VariableType) || (byAddress.Contains(v.Index) && Followed(v.VariableType)) ? AnalizaId.Zmienna(method, v.Index) : null;

    private void Step(Instruction i, State s)
    {
        var c = i.OpCode.Code;
        switch (c)
        {
            case Code.Nop: case Code.Conv_I4: case Code.Conv_U4: case Code.Conv_I: case Code.Conv_U: case Code.Conv_I8: case Code.Conv_U8:
            case Code.Conv_Ovf_I: case Code.Conv_Ovf_U: case Code.Conv_Ovf_I_Un: case Code.Conv_Ovf_U_Un: case Code.Conv_Ovf_I4: case Code.Conv_Ovf_U4:
            case Code.Conv_Ovf_I4_Un: case Code.Conv_Ovf_U4_Un: case Code.Castclass: case Code.Isinst: case Code.Volatile: case Code.Readonly: case Code.Constrained:
                return;
            case Code.Ldc_I4: case Code.Ldc_I4_0: case Code.Ldc_I4_1: case Code.Ldc_I4_2: case Code.Ldc_I4_3: case Code.Ldc_I4_4: case Code.Ldc_I4_5:
            case Code.Ldc_I4_6: case Code.Ldc_I4_7: case Code.Ldc_I4_8: case Code.Ldc_I4_M1: case Code.Ldc_I4_S:
                s.S.Add(Val.Of(i)); return;
            case Code.Ldnull: case Code.Ldstr: case Code.Ldc_R4: case Code.Ldc_R8: case Code.Ldc_I8: case Code.Ldftn: s.S.Add(Val.None); return;
            case Code.Conv_U2: case Code.Conv_I2: case Code.Conv_Ovf_U2: case Code.Conv_Ovf_I2: case Code.Conv_Ovf_U2_Un: case Code.Conv_Ovf_I2_Un:
                s.S.Add(s.Pop().Plain()); return;
            case Code.Ldarg: case Code.Ldarg_S: case Code.Ldarg_0: case Code.Ldarg_1: case Code.Ldarg_2: case Code.Ldarg_3: case Code.Ldarga: case Code.Ldarga_S:
            {
                int p = AnalizaId.IndeksArg(method, i) - (method.HasThis ? 1 : 0);
                s.S.Add(p >= 0 && Followed(method.Parameters[p].ParameterType) ? Val.Of(AnalizaId.Param(method, p)) : Val.None);
                return;
            }
            case Code.Starg: case Code.Starg_S:
            {
                int p = AnalizaId.IndeksArg(method, i) - (method.HasThis ? 1 : 0); var v = s.Pop();
                if (p >= 0 && Followed(method.Parameters[p].ParameterType)) Flow(v, AnalizaId.Param(method, p));
                return;
            }
            case Code.Ldloc: case Code.Ldloc_S: case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3:
            {
                var v = AnalizaId.ZmiennaInstrukcji(method, i); var key = Local(v);
                s.S.Add(key == null ? s.L[v.Index] : s.L[v.Index].With(Val.Of(key)));
                return;
            }
            case Code.Ldloca: case Code.Ldloca_S:
            {
                var key = Local((VariableDefinition)i.Operand);
                s.S.Add(key == null ? Val.None : Val.Of(key)); return;
            }
            case Code.Stloc: case Code.Stloc_S: case Code.Stloc_0: case Code.Stloc_1: case Code.Stloc_2: case Code.Stloc_3:
            {
                var v = AnalizaId.ZmiennaInstrukcji(method, i); var x = s.Pop(); var key = Local(v);
                s.L[v.Index] = x; if (key != null) Flow(x, key);
                return;
            }
            case Code.Ldfld: case Code.Ldflda: s.Pop(); goto case Code.Ldsfld;
            case Code.Ldsfld: case Code.Ldsflda:
            {
                var f = (FieldReference)i.Operand;
                s.S.Add(Followed(f.FieldType) ? (a.Pushed != null && a.Pushed.TryGetValue(i, out var ps) ? Val.Of(ps.Cast<object>().Concat(new object[] { AnalizaId.Pole(f) })) : Val.Of(AnalizaId.Pole(f))) : Val.None);
                return;
            }
            case Code.Stfld: { var v = s.Pop(); s.Pop(); var f = (FieldReference)i.Operand; if (Followed(f.FieldType)) Flow(v, AnalizaId.Pole(f)); return; }
            case Code.Stsfld: { var v = s.Pop(); var f = (FieldReference)i.Operand; if (Followed(f.FieldType)) Flow(v, AnalizaId.Pole(f)); return; }
            case Code.Dup: { var v = s.Pop(); s.S.Add(v); s.S.Add(v); return; }
            case Code.Ldind_Ref: case Code.Ldobj: case Code.Ldind_I2: case Code.Ldind_U2: case Code.Ldind_I4: case Code.Ldind_U4: return; // through an address
            case Code.Stind_Ref: case Code.Stobj: case Code.Stind_I2: case Code.Stind_I4:
            {
                var v = s.Pop(); foreach (var t in s.Pop().T.Keys) if (t is string) Flow(v, t);
                return;
            }
            case Code.Newarr:
            {
                var size = s.Pop();
                if (record) { tables[i] = new Table { At = i, In = method, Size = new[] { size }, Kind = ((TypeReference)i.Operand).Name + "[]" }; Use(size, new Sink { Kind = "size", What = i }); }
                s.S.Add(Val.Of(i)); return;
            }
            case Code.Ldlen: { var t = s.Pop(); if (record) foreach (var x in t.Exact()) lengths.Add(new Length { Of = x, In = method, At = i }); s.S.Add(Val.Of(i)); return; }
            case Code.Ldelem_Ref: { var x = s.Pop(); var t = s.Pop(); Reach(t, x, 0, i); s.S.Add(Elements(t)); return; }
            case Code.Stelem_Ref:
            {
                var v = s.Pop(); var x = s.Pop(); var t = s.Pop(); Reach(t, x, 0, i);
                if (record && v.T.Count > 0) elementStores.Add(new KeyValuePair<Val, Val>(t, v));
                return;
            }
            case Code.Ldelem_Any: case Code.Ldelema: case Code.Ldelem_I: case Code.Ldelem_I1: case Code.Ldelem_I2: case Code.Ldelem_I4: case Code.Ldelem_I8:
            case Code.Ldelem_U1: case Code.Ldelem_U2: case Code.Ldelem_U4: case Code.Ldelem_R4: case Code.Ldelem_R8:
            {
                var x = s.Pop(); var t = s.Pop(); Reach(t, x, 0, i);
                if (record && i.Operand is TypeReference et && a.TypyElementow.Contains(et.Name)) foreach (var k in x.Exact()) used.Add(k);
                s.S.Add(Result(i)); return;
            }
            case Code.Stelem_Any: case Code.Stelem_I: case Code.Stelem_I1: case Code.Stelem_I2: case Code.Stelem_I4: case Code.Stelem_I8: case Code.Stelem_R4: case Code.Stelem_R8:
            {
                s.Pop(); var x = s.Pop(); var t = s.Pop(); Reach(t, x, 0, i);
                if (record && i.Operand is TypeReference et && a.TypyElementow.Contains(et.Name)) foreach (var k in x.Exact()) used.Add(k);
                return;
            }
            case Code.Mul: case Code.Mul_Ovf: case Code.Mul_Ovf_Un: case Code.Shl: case Code.Div: case Code.Div_Un: case Code.Shr: case Code.Shr_Un:
            {
                var y = s.Pop(); var x = s.Pop();
                Use(x, new Sink { Kind = "math" }); Use(y, new Sink { Kind = "math" });
                int? k = Constant(y); var v = Val.Of(i); bool shift = c == Code.Shl || c == Code.Shr || c == Code.Shr_Un, mul = c == Code.Shl || c.ToString().StartsWith("Mul");
                if (k == null && mul && !shift && Constant(x) != null) { k = Constant(x); x = y; }
                if (k != null && shift) k = k >= 0 && k <= 6 ? 1 << k.Value : (int?)null;
                if (k != null && k > 0 && k <= 64) v = v.With(x.Scaled(mul ? new Scale(k.Value, 1, 0) : new Scale(1, k.Value, 0)));
                s.S.Add(v); return;
            }
            case Code.Add: case Code.Add_Ovf: case Code.Add_Ovf_Un: case Code.Sub: case Code.Sub_Ovf: case Code.Sub_Ovf_Un: case Code.Or:
            {
                var y = s.Pop(); var x = s.Pop(); int? ky = Constant(y), kx = Constant(x);
                Use(x, new Sink { Kind = "math" }); Use(y, new Sink { Kind = "math" });
                bool sub = c.ToString().StartsWith("Sub"); var v = Val.Of(i);
                Func<int?, Scale> by = k => new Scale(1, 1, k == null || k > 16 || k < -16 ? 2 : k == 0 ? 0 : 1);
                if (kx == null) v = v.With(x.Scaled(by(ky)));
                if (ky == null && !sub) v = v.With(y.Scaled(by(kx)));
                s.S.Add(v); return;
            }
            case Code.And:
            {
                var y = s.Pop(); var x = s.Pop(); int? k = Constant(y) ?? Constant(x); var o = Constant(y) != null ? x : y;
                Use(x, new Sink { Kind = "math" }); Use(y, new Sink { Kind = "math" });
                s.S.Add(k != null && (k >= NewRange - 1 && (k & (NewRange - 1)) == NewRange - 1) ? Val.Of(i).With(o) : Val.Of(i)); // & 0xFFFF never leaves the table
                return;
            }
            case Code.Beq: case Code.Beq_S: case Code.Bne_Un: case Code.Bne_Un_S: case Code.Ceq:
            case Code.Blt: case Code.Blt_S: case Code.Blt_Un: case Code.Blt_Un_S: case Code.Ble: case Code.Ble_S: case Code.Ble_Un: case Code.Ble_Un_S:
            case Code.Bgt: case Code.Bgt_S: case Code.Bgt_Un: case Code.Bgt_Un_S: case Code.Bge: case Code.Bge_S: case Code.Bge_Un: case Code.Bge_Un_S:
            case Code.Clt: case Code.Clt_Un: case Code.Cgt: case Code.Cgt_Un:
            {
                var y = s.Pop(); var x = s.Pop();
                if (record)
                {
                    bool order = !(c == Code.Beq || c == Code.Beq_S || c == Code.Bne_Un || c == Code.Bne_Un_S || c == Code.Ceq);
                    compares.Add(new Compare { At = i, A = x, B = y, Order = order, In = method });
                    Use(x, new Sink { Kind = "compare", Other = y, Order = order }); Use(y, new Sink { Kind = "compare", Other = x, Order = order });
                }
                if (i.OpCode.StackBehaviourPush != StackBehaviour.Push0) s.S.Add(Val.None);
                return;
            }
            case Code.Box:
            {
                var v = s.Pop();
                if (record && i.Operand is TypeReference bt && bt.MetadataType == MetadataType.UInt16 && i.Previous != null && i.Previous.OpCode.Code == Code.Conv_U2) boxes[i] = v;
                s.S.Add(v); return;
            }
            case Code.Unbox_Any: { var v = s.Pop(); s.S.Add(v.With(Result(i))); return; }
            case Code.Ret: if (s.S.Count > 0) { var v = s.Pop(); if (Followed(method.ReturnType)) Flow(v, AnalizaId.Zwrot(method)); } return;
            case Code.Call: case Code.Callvirt: case Code.Newobj: Invoke(i, s); return;
            case Code.Pop: s.Pop(); return;
        }
        int pop = AnalizaId.Zdejmowane(i, s.S.Count), push = AnalizaId.Kladzione(i);
        for (int k = 0; k < pop; k++) Use(s.Pop(), new Sink { Kind = "other", What = c.ToString() });
        for (int k = 0; k < push; k++) s.S.Add(Val.Of(i));
    }

    private sealed class Length { public object Of; public MethodDefinition In; public Instruction At; }
    private readonly List<Length> lengths = new List<Length>();
    // Values given to Write... or Add... of the libraries, per method: "write the number of every marked object".
    private readonly Dictionary<MethodDefinition, HashSet<object>> written = new Dictionary<MethodDefinition, HashSet<object>>();
    private Val Elements(Val t) => Val.Of(t.Exact().Where(x => !(x is Element e) || e.Depth < 3).Select(x => (object)new Element(x)));

    private readonly Dictionary<MethodReference, MethodDefinition> resolved = new Dictionary<MethodReference, MethodDefinition>();
    private MethodDefinition Own(MethodReference r)
    {
        if (r is MethodDefinition d) return d;
        if (resolved.TryGetValue(r, out d)) return d;
        var scope = r.DeclaringType is ArrayType ? null : r.DeclaringType.GetElementType().Scope;
        string n = scope is AssemblyNameReference an ? an.Name : scope is ModuleDefinition md ? md.Assembly?.Name.Name : null;
        if (n != null && own.Contains(n))
            try
            {
                d = r.Resolve();
                // The resolver may read its own copy of another DLL of this mod: take the method from the module that we change.
                if (d != null && !mods.Contains(d.Module))
                {
                    var type = mods.Where(x => x.Assembly?.Name.Name == n).Select(x => x.GetType(d.DeclaringType.FullName)).FirstOrDefault(x => x != null);
                    d = type?.Methods.FirstOrDefault(x => x.FullName == d.FullName);
                }
            }
            catch { d = null; }
        resolved[r] = d;
        return d;
    }

    private static readonly HashSet<string> Harmless = new HashSet<string> {
        "System.Array::GetLength", "System.Array::get_Length", "System.Array::get_LongLength", "System.Array::GetLongLength", "System.Array::GetUpperBound", "System.Array::GetLowerBound", "System.Array::Clone", "System.Array::GetEnumerator",
        "System.Array::IndexOf", "System.Array::Clear", "System.Array::Copy", "System.Array::Resize", "System.Array::get_Rank", "System.Threading.Monitor::Enter", "System.Threading.Monitor::Exit", "System.Object::GetType",
        "System.Collections.BitArray::get_Length", "System.Collections.BitArray::get_Count", "System.Collections.BitArray::SetAll", "System.String::Concat", "System.String::Format", "System.GC::KeepAlive",
        "System.Object::ReferenceEquals", "System.Array::GetValue", "System.Array::SetValue", "System.Object::ToString", "System.Object::Equals" };

    private void Invoke(Instruction i, State s)
    {
        var r = (MethodReference)i.Operand; int n = r.Parameters.Count;
        var arg = new Val[n]; for (int k = n - 1; k >= 0; k--) arg[k] = s.Pop();
        Val self = r.HasThis && i.OpCode.Code != Code.Newobj ? s.Pop() : Val.None;
        bool returns = i.OpCode.Code == Code.Newobj || r.ReturnType.MetadataType != MetadataType.Void;
        // T[,]
        if (r.DeclaringType is ArrayType at)
        {
            if (i.OpCode.Code == Code.Newobj)
            {
                if (record) { tables[i] = new Table { At = i, In = method, Size = arg, Kind = at.Name }; for (int k = 0; k < n; k++) Use(arg[k], new Sink { Kind = "size", What = i, Dim = k }); }
                s.S.Add(Val.Of(i)); return;
            }
            for (int k = 0; k < n && k < at.Rank; k++) Reach(self, arg[k], k, i);
            if (returns) s.S.Add(Result(i));
            return;
        }
        string type = r.DeclaringType.FullName, name = type + "::" + r.Name;
        if (i.OpCode.Code == Code.Newobj && type == "System.Collections.BitArray" && n > 0 && r.Parameters[0].ParameterType.MetadataType == MetadataType.Int32)
        {
            if (record) { tables[i] = new Table { At = i, In = method, Size = new[] { arg[0] }, Kind = "BitArray" }; Use(arg[0], new Sink { Kind = "size", What = i }); }
            s.S.Add(Val.Of(i)); return;
        }
        if (type == "System.Collections.BitArray" && (r.Name == "get_Item" || r.Name == "Get" || r.Name == "Set" || r.Name == "set_Item"))
        { Reach(self, arg[0], 0, i); if (returns) s.S.Add(Val.None); return; }
        if (type == "System.Collections.BitArray" && (r.Name == "And" || r.Name == "Or" || r.Name == "Xor"))
        { if (record) copies.Add(new KeyValuePair<Val, Val>(self, arg[0])); s.S.Add(self); return; }
        if (type == "System.Array")
        {
            if (r.Name == "CreateInstance" && n == 2 && r.Parameters[1].ParameterType.MetadataType == MetadataType.Int32)
            {
                if (record) { tables[i] = new Table { At = i, In = method, Size = new[] { arg[1] }, Kind = "Array" }; Use(arg[1], new Sink { Kind = "size", What = i }); }
                s.S.Add(Val.Of(i)); return;
            }
            if (r.Name == "Resize" && n == 2)
            {
                if (record)
                {
                    tables[i] = new Table { At = i, In = method, Size = new[] { arg[1] }, Kind = "Array" }; Use(arg[1], new Sink { Kind = "size", What = i });
                    foreach (var t in arg[0].T.Keys) if (t is string) Flow(Val.Of(i), t);
                }
                return;
            }
            if (r.Name == "GetValue" && n == 1) { Reach(self, arg[0], 0, i); s.S.Add(Val.None); return; }
            if (r.Name == "SetValue" && n == 2) { Reach(self, arg[1], 0, i); return; }
            if (r.Name == "Clear" && record) Use(arg[2], new Sink { Kind = "length", What = arg[0] });
            if (r.Name == "Copy" && record)
            {
                var to = n == 3 ? arg[1] : arg[2]; copies.Add(new KeyValuePair<Val, Val>(arg[0], to));
                Use(arg[n - 1], new Sink { Kind = "length", What = arg[0].With(to) });
            }
            if (r.Name == "Clone" ) { s.S.Add(Val.Of(i)); return; }
            if (r.Name == "get_Length" || r.Name == "GetLength") { if (record) foreach (var x in self.Exact()) lengths.Add(new Length { Of = x, In = method, At = i }); }
        }
        var d = Own(r);
        if (d != null)
        {
            if (record)
            {
                string key = AnalizaId.Klucz(d);
                if (!calls.TryGetValue(key, out var l)) calls[key] = l = new List<Call>();
                if (arg.Any(x => x.T.Count > 0)) l.Add(new Call { In = method, Args = arg });
                for (int k = 0; k < n && k < d.Parameters.Count; k++)
                {
                    if (!Followed(d.Parameters[k].ParameterType)) continue;
                    string p = AnalizaId.Param(d, k);
                    Flow(arg[k], p);
                    if (d.Parameters[k].ParameterType is ByReferenceType) foreach (var t in arg[k].T.Keys) if (t is string) Flow(Val.Of(p), t);
                }
            }
            if (returns) s.S.Add(i.OpCode.Code == Code.Newobj ? Val.Of(i) : Followed(d.ReturnType) ? Result(i, AnalizaId.Zwrot(d)) : Val.None);
            return;
        }
        if (record)
            for (int k = -1; k < n; k++)
            {
                var v = k < 0 ? self : arg[k];
                if (v.T.Count == 0) continue;
                bool isLength = type == "System.Array" && (r.Name == "Clear" || r.Name == "Copy") && k == n - 1;
                if (k >= 0 && (r.Name.StartsWith("Write") || r.Name.StartsWith("Add")))
                {
                    if (!written.TryGetValue(method, out var w)) written[method] = w = new HashSet<object>();
                    foreach (var t in v.Exact()) if (!(t is Instruction ci && Constant(ci) != null)) w.Add(t);
                }
                if (!Harmless.Contains(name)) Escape(v, r.DeclaringType.Name + "." + r.Name);
                if (!isLength && !name.StartsWith("System.String::") && !name.EndsWith("::ToString")) Use(v, new Sink { Kind = "other", What = r.DeclaringType.Name + "." + r.Name });
            }
        if (returns) s.S.Add(Result(i));
    }

    // ---------- 2. the whole mod ----------
    private readonly Dictionary<object, HashSet<Instruction>> points = new Dictionary<object, HashSet<Instruction>>();
    private readonly Dictionary<object, HashSet<Scale>> carries = new Dictionary<object, HashSet<Scale>>();
    private readonly Dictionary<Instruction, HashSet<Instruction>> heap = new Dictionary<Instruction, HashSet<Instruction>>();

    private bool IsNumberSlot(object t) => t is string k && a.DoPoszerzenia(k);

    private void Solve()
    {
        // Used as a number: indexes a game table or goes to a place that AnalizaId knows to be a number. Goes back to the origins.
        foreach (var k in into.Keys.Concat(into.Values.SelectMany(x => x.Keys)).ToList()) if (IsNumberSlot(k)) used.Add(k);
        foreach (var x in accesses) foreach (var k in x.Index.T.Keys) if (IsNumberSlot(k)) used.Add(k);
        foreach (var x in boxes.Values) foreach (var k in x.T.Keys) if (IsNumberSlot(k)) used.Add(k);
        foreach (var x in compares) { foreach (var k in x.A.T.Keys) if (IsNumberSlot(k)) used.Add(k); foreach (var k in x.B.T.Keys) if (IsNumberSlot(k)) used.Add(k); }
        var work = new Queue<object>(used);
        while (work.Count > 0)
            if (into.TryGetValue(work.Dequeue(), out var from))
                foreach (var kv in from)
                    if (kv.Value.Contains(One) && !(kv.Key is Instruction ci && Constant(ci) != null) && used.Add(kv.Key)) work.Enqueue(kv.Key);
        // Carries a number: from there forward, also multiplied (number * 2 + end) or divided (number >> 6).
        var outOf = new Dictionary<object, List<KeyValuePair<object, Scale>>>();
        foreach (var slot in into) foreach (var kv in slot.Value) foreach (var sc in kv.Value)
        {
            if (!outOf.TryGetValue(kv.Key, out var l)) outOf[kv.Key] = l = new List<KeyValuePair<object, Scale>>();
            l.Add(new KeyValuePair<object, Scale>(slot.Key, sc));
        }
        foreach (var t in used) { carries[t] = new HashSet<Scale> { One }; work.Enqueue(t); }
        while (work.Count > 0)
        {
            var t = work.Dequeue();
            if (!outOf.TryGetValue(t, out var l)) continue;
            foreach (var e in l)
            {
                if (!carries.TryGetValue(e.Key, out var have)) carries[e.Key] = have = new HashSet<Scale>();
                bool more = false;
                if (have.Count < 12) foreach (var sc in carries[t].ToList()) { var x = sc.Then(e.Value); if (x.Small && have.Add(x)) more = true; }
                if (more) work.Enqueue(e.Key);
            }
        }
        // Which tables may be where.
        for (bool more = true; more;)
        {
            more = false;
            foreach (var slot in into)
                foreach (var kv in slot.Value)
                {
                    if (!kv.Value.Contains(One)) continue;
                    var p = PointsTo(kv.Key);
                    if (p.Count == 0) continue;
                    if (!points.TryGetValue(slot.Key, out var have)) points[slot.Key] = have = new HashSet<Instruction>();
                    foreach (var x in p.ToList()) if (have.Add(x)) more = true;
                }
            foreach (var e in elementStores)
                foreach (var t in e.Key.Exact()) foreach (var table in PointsTo(t).ToList())
                    foreach (var v in e.Value.Exact()) foreach (var x in PointsTo(v).ToList())
                    {
                        if (!heap.TryGetValue(table, out var have)) heap[table] = have = new HashSet<Instruction>();
                        if (have.Add(x)) more = true;
                    }
        }
    }

    private static readonly HashSet<Instruction> Nothing = new HashSet<Instruction>();
    private HashSet<Instruction> PointsTo(object t)
    {
        if (t is Instruction i) return tables.ContainsKey(i) ? new HashSet<Instruction> { i } : Nothing;
        if (t is Element e)
        {
            var r = new HashSet<Instruction>();
            foreach (var x in PointsTo(e.Of)) if (heap.TryGetValue(x, out var h)) r.UnionWith(h);
            return r;
        }
        return points.TryGetValue(t, out var p) ? p : Nothing;
    }
    private HashSet<Instruction> PointsTo(Val v) { var r = new HashSet<Instruction>(); foreach (var t in v.Exact()) r.UnionWith(PointsTo(t)); return r; }

    private sealed class Proof { public readonly Dictionary<Scale, string> Sure = new Dictionary<Scale, string>(), Unsure = new Dictionary<Scale, string>(); }
    private readonly Dictionary<Instruction, Proof[]> proofs = new Dictionary<Instruction, Proof[]>();
    private readonly Dictionary<Instruction, HashSet<object>> indexes = new Dictionary<Instruction, HashSet<object>>();
    private readonly HashSet<Instruction> variableIndex = new HashSet<Instruction>();

    private bool ParameterOf(object t, MethodDefinition m, out int index)
    {
        index = -1;
        if (!(t is string k) || k[0] != 'P' || !parameterOf.TryGetValue(k, out var p) || p.Key != m) return false;
        index = p.Value; return true;
    }

    // Tables of helper methods (Set(table, number)) are judged per call: one helper may serve a table of roads and a texture.
    private void Judge(Access x, Val index, int depth)
    {
        bool ofParameter = ParameterOf(x.Of, x.In, out int tableArg);
        foreach (var kv in index.T)
        {
            if (ofParameter && ParameterOf(kv.Key, x.In, out int indexArg))
            {
                if (depth > 4 || !calls.TryGetValue(AnalizaId.Klucz(x.In), out var from)) continue;
                foreach (var call in from)
                    foreach (var sc in kv.Value)
                        foreach (var t in call.Args[tableArg].Exact())
                            Judge(new Access { Of = t, Dim = x.Dim, In = call.In, At = x.At }, call.Args[indexArg].Scaled(sc), depth + 1);
                continue;
            }
            var where = PointsTo(x.Of);
            if (where.Count == 0) continue;
            carries.TryGetValue(kv.Key, out var have);
            foreach (var table in where)
            {
                if (!indexes.TryGetValue(table, out var ix)) indexes[table] = ix = new HashSet<object>();
                if (kv.Value.Contains(One)) ix.Add(kv.Key);
                if (!(kv.Key is Instruction ci && Constant(ci) != null)) variableIndex.Add(table);
                if (have == null || x.Dim >= tables[table].Size.Length) continue;
                if (!proofs.TryGetValue(table, out var p)) proofs[table] = p = Enumerable.Range(0, tables[table].Size.Length).Select(_ => new Proof()).ToArray();
                foreach (var c in have) foreach (var sc in kv.Value)
                {
                    var f = c.Then(sc); if (!f.Small) continue;
                    var d = f.Sure ? p[x.Dim].Sure : p[x.Dim].Unsure; f.O = 0;
                    if (!d.ContainsKey(f)) d[f] = Name(x.In);
                }
            }
        }
    }

    private static string Name(MethodDefinition m) => m.DeclaringType.Name + "." + m.Name;

    private string TableName(Table t)
    {
        var n = t.At.Next;
        if (n != null && n.OpCode.Code == Code.Dup) n = n.Next;
        if (n != null)
            if ((n.OpCode.Code == Code.Stfld || n.OpCode.Code == Code.Stsfld)) { var f = (FieldReference)n.Operand; return f.DeclaringType.Name + "." + f.Name + " (" + t.Kind + ")"; }
        var slot = points.Where(p => p.Key is string s && s[0] == 'F' && p.Value.Contains(t.At)).Select(p => (string)p.Key).OrderBy(x => x).FirstOrDefault();
        return (slot != null ? slot.Substring(2).Replace("::", ".").Replace("<", "").Replace(">k__BackingField", "") : "in " + Name(t.In)) + " (" + t.Kind + ")";
    }

    // Constants that end up in a value: null = also something that is not a constant.
    private void Constants(Val v, HashSet<Instruction> found, ref bool other, HashSet<object> seen)
    {
        foreach (var kv in v.T)
        {
            if (!kv.Value.Contains(One)) continue;
            if (kv.Key is Instruction i) { if (Constant(i) != null) found.Add(i); else if (!(i.OpCode.Code == Code.Unbox_Any)) other = true; }
            else if (kv.Key is string s)
            {
                if (!seen.Add(s)) continue;
                if (into.TryGetValue(s, out var from)) foreach (var f in from) { if (f.Value.Contains(One)) Constants(Val.Of(f.Key), found, ref other, seen); else other = true; }
                else other = true;
            }
        }
    }

    private static readonly string[] Saving = { "ColossalFramework.IO.", "System.IO.BinaryWriter", "System.IO.BinaryReader", "System.IO.Stream", "System.IO.MemoryStream", "System.IO.FileStream",
        "System.BitConverter", "System.Runtime.Serialization.", "System.Xml.", "ICities.ISerializableData", "System.Buffer" };
    private static bool Saves(MethodDefinition m) => m.Body.Instructions.Any(i => i.Operand is MethodReference r && Saving.Any(x => r.DeclaringType.FullName.StartsWith(x)));

    public void Find()
    {
        var list = mods.Where(Worth).ToList();
        if (list.Count == 0) return;
        foreach (var m in mods.SelectMany(x => AnalizaId.Wszystkie(x.Types)).SelectMany(t => t.Methods))
        {
            for (int k = 0; k < m.Parameters.Count; k++) parameterOf[AnalizaId.Param(m, k)] = new KeyValuePair<MethodDefinition, int>(m, k);
            if (!m.IsVirtual) continue;
            // A call through a base class or an interface reaches the method that implements it.
            var family = new List<MethodReference>(m.Overrides);
            try { var b = AnalizaId.Bazowa(m); if (b != null) family.Add(b); } catch { }
            foreach (var ii in m.DeclaringType.Interfaces)
            {
                TypeDefinition it = null; try { it = ii.InterfaceType.Resolve(); } catch { }
                if (it != null && own.Contains(it.Module.Assembly?.Name.Name ?? "")) family.AddRange(it.Methods.Where(x => x.Name == m.Name && x.Parameters.Count == m.Parameters.Count).Cast<MethodReference>());
            }
            foreach (var b in family)
            {
                record = true;
                for (int k = 0; k < m.Parameters.Count && k < b.Parameters.Count; k++) if (Followed(m.Parameters[k].ParameterType)) Flow(Val.Of(AnalizaId.Param(b, k)), AnalizaId.Param(m, k));
                if (Followed(m.ReturnType)) Flow(Val.Of(AnalizaId.Zwrot(m)), AnalizaId.Zwrot(b));
            }
        }
        foreach (var mod in mods)
            foreach (var m in AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(x => x.HasBody))
            {
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code == Code.Ldc_I4 || i.OpCode.Code == Code.Box) moduleOf[i] = mod;
                    if (i.OpCode.Code == Code.Ldc_I4) before[i] = (int)i.Operand;
                }
                Interpret(m);
            }
        if (!tables.Values.Any(t => t.Size.Any(HasOldRange))) return;
        Solve();
        foreach (var x in accesses) Judge(x, x.Index, 0);
        // Tables copied into each other must grow together.
        for (int round = 0; round < 3; round++)
            foreach (var c in copies)
            {
                var one = PointsTo(c.Key); var two = PointsTo(c.Value);
                foreach (var x in one) foreach (var y in two) { Share(x, y); Share(y, x); }
            }
        Decide();
        FindBoxes();
    }

    private bool HasOldRange(Val v)
    {
        var f = new HashSet<Instruction>(); bool o = false; Constants(v, f, ref o, new HashSet<object>());
        return f.Any(x => Candidate(Constant(x).Value));
    }

    private void Share(Instruction from, Instruction to)
    {
        if (from == to || !proofs.TryGetValue(from, out var p) || p.Length != 1 || tables[to].Size.Length != 1) return;
        if (!proofs.TryGetValue(to, out var q)) proofs[to] = q = new[] { new Proof() };
        foreach (var s in p[0].Sure) if (!q[0].Sure.ContainsKey(s.Key)) q[0].Sure[s.Key] = "copied, " + s.Value;
    }

    private sealed class Plan { public Table T; public int Dim, Old, New; public HashSet<Instruction> From; public string Proof; }

    private void Decide()
    {
        var growing = new HashSet<Table>(); var plans = new List<Plan>(); var refused = new Dictionary<Instruction, string>();
        var saves = new Dictionary<MethodDefinition, bool>();
        Func<MethodDefinition, bool> saving = m => { if (!saves.TryGetValue(m, out var v)) saves[m] = v = Saves(m); return v; };
        Action<object, string> refuse = (t, why) => { foreach (var x in PointsTo(t)) if (!refused.ContainsKey(x)) refused[x] = why; };
        foreach (var e in escapes) refuse(e.Key, "is passed as a whole to " + e.Value);
        // Written to or read from a save as a whole: a larger table would change the format of the save.
        // When the numbers themselves are written (only the marked objects), the size of the table does not matter.
        Func<MethodDefinition, Val, bool> numbers = (m, index) => written.TryGetValue(m, out var w) && index.Exact().Any(w.Contains);
        foreach (var l in lengths)
            if (saving(l.In) && ((written.TryGetValue(l.In, out var w) && w.Contains(l.At)) || !accesses.Any(x => x.In == l.In && x.Of.Equals(l.Of) && numbers(l.In, x.Index))))
                refuse(l.Of, "is saved or loaded as a whole in " + Name(l.In));
        var bounded = new Dictionary<MethodDefinition, HashSet<object>>();
        foreach (var c in compares)
            foreach (var pair in new[] { new[] { c.A, c.B }, new[] { c.B, c.A } })
                if (c.Order && saving(c.In) && Constant(pair[0]) is int v && Candidate(v))
                { if (!bounded.TryGetValue(c.In, out var b)) bounded[c.In] = b = new HashSet<object>(); foreach (var t in pair[1].Exact()) b.Add(t); }
        foreach (var x in accesses) if (bounded.TryGetValue(x.In, out var b) && x.Index.Exact().Any(b.Contains) && !numbers(x.In, x.Index)) refuse(x.Of, "is saved or loaded as a whole in " + Name(x.In));

        foreach (var t in tables.Values)
            for (int dim = 0; dim < t.Size.Length; dim++)
            {
                var from = new HashSet<Instruction>(); bool other = false; Constants(t.Size[dim], from, ref other, new HashSet<object>());
                from.RemoveWhere(x => Constant(x) < 256);
                if (from.Count == 0) continue;
                if (other) growing.Add(t); // the size also comes from a calculation: such a table usually grows by itself
                proofs.TryGetValue(t.At, out var p);
                var sure = p == null ? null : p[dim].Sure; var values = from.Select(x => Constant(x).Value).Distinct().ToList();
                if (sure != null && sure.Count > 0)
                {
                    foreach (var old in values)
                    {
                        var fits = sure.Where(s => NewSize(old, s.Key) > 0).ToList();
                        var sizes = fits.Select(s => NewSize(old, s.Key)).Distinct().ToList();
                        if (sizes.Count == 1) plans.Add(new Plan { T = t, Dim = dim, Old = old, New = sizes[0], From = new HashSet<Instruction>(from.Where(x => Constant(x) == old)), Proof = fits[0].Key + " in " + fits[0].Value });
                        else if (old < NewRange && old >= 1024) Possible(t, from,  "[" + old + "], index " + sure.First().Key + " in " + sure.First().Value + ", the size is not a range of the game");
                    }
                    if (values.Count > 1 && plans.Any(x => x.T == t) && (plans.Count(x => x.T == t && x.Dim == dim) != values.Count || plans.Where(x => x.T == t && x.Dim == dim).Select(x => x.New).Distinct().Count() > 1)) refused[t.At] = "has different sizes: " + string.Join(", ", values.Select(x => x.ToString()).ToArray());
                }
                else if (p != null && p[dim].Unsure.Count > 0 && values.Any(v => p[dim].Unsure.Keys.Any(s => NewSize(v, s) > 0)))
                    Possible(t, from, "[" + values[0] + "], index made from an object number in " + p[dim].Unsure.First().Value);
                else if (values.Any(v => OldRanges.Contains(v)) && variableIndex.Contains(t.At) && Hint(TableName(t)))
                    Possible(t, from, "[" + values.First(v => OldRanges.Contains(v)) + "], the name suggests object numbers, the index is not proven");
            }

        // A constant may serve several places (static int Size = 65536). It changes only when all of them belong to such tables.
        for (bool again = true; again;)
        {
            again = false;
            foreach (var plan in plans.ToList())
            {
                string why = null;
                if (!refused.TryGetValue(plan.T.At, out why))
                    foreach (var c in plan.From) { why = Blocked(c, plans.Where(x => !refused.ContainsKey(x.T.At)).ToList(), new HashSet<object>()); if (why != null) break; }
                // Tables copied into each other: both or none.
                if (why == null)
                    foreach (var c in copies)
                    {
                        var one = PointsTo(c.Key); var two = PointsTo(c.Value);
                        var others = one.Contains(plan.T.At) ? two : two.Contains(plan.T.At) ? one : null;
                        if (others != null && others.Any(o => refused.ContainsKey(o))) { why = "is copied to or from a table that must stay"; break; }
                    }
                if (why == null) continue;
                refused[plan.T.At] = why; plans.Remove(plan); again = true;
                Possible(plan.T, plan.From, "[" + plan.Old + "], index " + plan.Proof + ", but it " + why);
            }
        }
        foreach (var plan in plans)
        {
            foreach (var c in plan.From) newValues[c] = plan.New;
            Note(changedTables, plan.T.In.Module, plan.From, TableName(plan.T) + " " + plan.Old + " -> " + plan.New + " [" + plan.Proof + "]");
        }
        foreach (var kv in possible) if (!growing.Contains(kv.Key) && !plans.Any(x => x.T == kv.Key)) Note(doubtful, kv.Key.In.Module, kv.Value.Key, TableName(kv.Key) + " " + kv.Value.Value);

        // Loops, limits and Array.Clear that belong to the enlarged tables.
        foreach (var kv in sinks)
        {
            if (!(kv.Key is Instruction c) || newValues.ContainsKey(c)) continue;
            int v = Constant(c).Value; int to = 0; bool all = true;
            foreach (var s in kv.Value)
            {
                int n = 0;
                if (s.Kind == "compare" && s.Order) n = Limit(v, s.Other, c, plans);
                else if (s.Kind == "length") { var owner = PointsTo((Val)s.What); if (owner.Count > 0 && owner.All(o => plans.Any(p => p.T.At == o && p.Old == v))) n = plans.First(p => owner.Contains(p.T.At)).New; }
                if (n == 0) all = false; else to = n;
            }
            if (to != 0 && all && !into.Values.Any(x => x.ContainsKey(c))) newValues[c] = to;
            else if (to != 0) Note(doubtful, kv.Value[0].In.Module, new HashSet<Instruction> { c }, "limit " + v + " in " + Name(kv.Value[0].In) + " belongs to an enlarged table, but it is also used elsewhere");
        }
        // Loop counters and indexes that are still 16-bit would never reach the new end.
        foreach (var plan in plans)
            if (indexes.TryGetValue(plan.T.At, out var ix))
                foreach (var t in ix) if (t is string k && a.TypSlotu(k) == "System.UInt16" && !a.DoPoszerzenia(k)) a.Polacz(k, AnalizaId.Korzen);
    }

    private static readonly string[] Hints = { "segment", "node", "building", "vehicle", "citizen", "prop", "block", "instance", "road", "stop", "junction", "intersection" };
    // Only the name of the field counts: BuildingPrefab.CreateTexture says nothing about the table.
    private static bool Hint(string table) => !table.StartsWith("in ") && Hints.Any(h => table.Substring(table.LastIndexOf('.', table.IndexOf(" (")) + 1).IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0);

    // New limit for "x < old" when x goes into an enlarged table (or is a number of an object and the table has the same size).
    private int Limit(int v, Val other, Instruction at, List<Plan> plans)
    {
        foreach (var p in plans)
        {
            if ((p.Old != v && p.Old != v + 1) || !moduleOf.TryGetValue(at, out var m) || m != p.T.In.Module) continue;
            bool index = indexes.TryGetValue(p.T.At, out var ix) && other.Exact().Any(ix.Contains);
            bool number = p.New == NewRange && other.Exact().Any(t => carries.TryGetValue(t, out var c) && c.Contains(One));
            if (index || number) return p.Old == v ? p.New : p.New - 1;
        }
        return 0;
    }

    // Why this constant (or a field or parameter that holds it) cannot change. null = every use belongs to an enlarged table.
    private string Blocked(object t, List<Plan> plans, HashSet<object> seen)
    {
        if (!seen.Add(t)) return null;
        if (sinks.TryGetValue(t, out var l))
            foreach (var s in l)
                switch (s.Kind)
                {
                    case "size": if (!plans.Any(p => p.T.At == s.What && p.Dim == s.Dim)) return "shares its size with another table in " + Name(s.In); break;
                    case "length": { var o = PointsTo((Val)s.What); if (!o.All(x => plans.Any(p => p.T.At == x))) return "shares its size with another table in " + Name(s.In); break; }
                    case "compare":
                        if (!plans.Any(p => (indexes.TryGetValue(p.T.At, out var ix) && s.Other.Exact().Any(ix.Contains)) || s.Other.Exact().Any(x => carries.ContainsKey(x)))) return "has a size compared with something else in " + Name(s.In);
                        break;
                    default: return "has a size also used in " + Name(s.In) + (s.What == null ? "" : " (" + s.What + ")");
                }
        foreach (var slot in into) if (slot.Value.TryGetValue(t, out var how) && how.Contains(One)) { var why = Blocked(slot.Key, plans, seen); if (why != null) return why; }
        return null;
    }

    // object[] { (ushort)i, ... } for MethodInfo.Invoke: the number is cut before the game gets it.
    private void FindBoxes()
    {
        foreach (var kv in boxes)
        {
            var n = kv.Key.Next;
            if (n == null || n.OpCode.Code != Code.Stelem_Ref || !kv.Value.Exact().Any(t => carries.TryGetValue(t, out var c) && c.Contains(One))) continue;
            newBoxes.Add(kv.Key);
        }
        if (newBoxes.Count == 0) return;
        foreach (var m in mods.SelectMany(x => AnalizaId.Wszystkie(x.Types)).SelectMany(t => t.Methods).Where(x => x.HasBody))
            if (!m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "Invoke" && (r.DeclaringType.FullName == "System.Reflection.MethodBase" || r.DeclaringType.FullName == "System.Reflection.MethodInfo")))
                foreach (var i in m.Body.Instructions) newBoxes.Remove(i);
    }

    private readonly Dictionary<Table, KeyValuePair<HashSet<Instruction>, string>> possible = new Dictionary<Table, KeyValuePair<HashSet<Instruction>, string>>();
    private void Possible(Table t, HashSet<Instruction> from, string text) { possible[t] = new KeyValuePair<HashSet<Instruction>, string>(from, text); }

    private static void Note(Dictionary<ModuleDefinition, List<KeyValuePair<HashSet<Instruction>, string>>> to, ModuleDefinition mod, HashSet<Instruction> from, string text)
    {
        if (!to.TryGetValue(mod, out var l)) to[mod] = l = new List<KeyValuePair<HashSet<Instruction>, string>>();
        if (!l.Any(x => x.Value == text)) l.Add(new KeyValuePair<HashSet<Instruction>, string>(from, text));
    }

    // ---------- 3. changes ----------
    // For the comparison with the rules written by hand for single mods: table, value found in the file, value of this rule.
    public static List<string> Compared;

    // After all other rules: a constant that they have already changed is left alone.
    public int Apply(ModuleDefinition mod, List<string> report)
    {
        Func<HashSet<Instruction>, bool> untouched = from => from.Any(c => c.OpCode.Code == Code.Ldc_I4 && (int)c.Operand == before[c]);
        List<KeyValuePair<HashSet<Instruction>, string>> own, left;
        changedTables.TryGetValue(mod, out own); doubtful.TryGetValue(mod, out left);
        var tables = (own ?? new List<KeyValuePair<HashSet<Instruction>, string>>()).Where(x => untouched(x.Key)).Select(x => x.Value).OrderBy(x => x).ToArray();
        var possible = (left ?? new List<KeyValuePair<HashSet<Instruction>, string>>()).Where(x => untouched(x.Key)).Select(x => x.Value).OrderBy(x => x).ToArray();
        if (Compared != null)
        {
            foreach (var x in own ?? new List<KeyValuePair<HashSet<Instruction>, string>>())
                foreach (var c in x.Key) Compared.Add((untouched(x.Key) ? "RULE ONLY  " : (int)c.Operand == newValues[c] ? "SAME       " : "DIFFERENT  ") + mod.Name + " " + x.Value + " other rules: " + c.Operand);
            foreach (var x in left ?? new List<KeyValuePair<HashSet<Instruction>, string>>()) if (!untouched(x.Key)) Compared.Add("HAND ONLY  " + mod.Name + " " + x.Value);
        }
        int n = 0, b = 0;
        foreach (var kv in newValues)
            if (moduleOf.TryGetValue(kv.Key, out var m) && m == mod && kv.Key.OpCode.Code == Code.Ldc_I4 && (int)kv.Key.Operand == before[kv.Key]) { kv.Key.Operand = kv.Value; n++; }
        foreach (var i in newBoxes)
            if (moduleOf[i] == mod && i.Operand is TypeReference t && t.MetadataType == MetadataType.UInt16) { Rzutowanie16.Usun(i.Previous); i.Operand = mod.TypeSystem.UInt32; b++; }
        if (n > 0) report.Add("Tables indexed by object number, " + n + " constants: " + string.Join("; ", tables));
        if (b > 0) report.Add("Object numbers given to MethodInfo.Invoke 16 -> 32 bits: " + b);
        foreach (var x in possible) report.Add("possible fixed-size table: " + x);
        return n + b;
    }
}
