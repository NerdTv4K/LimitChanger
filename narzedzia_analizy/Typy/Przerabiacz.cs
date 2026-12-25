using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Usunięcie przycięcia do 16 bitów przy poszerzaniu numeru na uint. Zamiast nop: conv.u4 / conv.i4 – dla int32 bez zmian
// wartości, a gdy na stosie jest float/long (np. TM:PE: new KmphValue((ushort)(speed*…))), nadal jest poprawna konwersja.
// Sam nop zostawiał float jako argument uint → InvalidProgramException (pusty panel limitów prędkości TM:PE).
public static class Rzutowanie16
{
    public static void Usun(Instruction i)
    {
        switch (i.OpCode.Code)
        {
            case Code.Conv_U2: case Code.Conv_Ovf_U2: case Code.Conv_Ovf_U2_Un: i.OpCode = OpCodes.Conv_U4; break;
            case Code.Conv_I2: case Code.Conv_Ovf_I2: case Code.Conv_Ovf_I2_Un: i.OpCode = OpCodes.Conv_I4; break;
            default: i.OpCode = OpCodes.Nop; break;
        }
        i.Operand = null;
    }
}

// Poszerza numer obiektu z ushort na uint na podstawie AnalizaId:
// typy pól/parametrów/zmiennych/zwrotów, tablice ushort[] → uint[], rzutowania conv.u2, dostępy do tablic i adresów,
// Array16<T> → Array32<T> dla typu elementu. Wszystkie decyzje zapadają PRZED zmianami (klucze miejsc zależą od sygnatur).
public sealed class PrzerabiaczId
{
    private readonly ModuleDefinition mod;
    private readonly AnalizaId a;
    public readonly List<string> Raport = new List<string>();
    public readonly List<string> Bledy = new List<string>();

    public PrzerabiaczId(ModuleDefinition mod, AnalizaId a) { this.mod = mod; this.a = a; }

    public int Zmian, ZmienionychOdwolan;

    private bool Poszerz(string slot) => a.DoPoszerzenia(slot);
    private bool PoszerzTab(string slot) => a.DoPoszerzenia(AnalizaId.Element(slot));

    public void Wykonaj()
    {
        var u32 = mod.TypeSystem.UInt32;
        var typy = AnalizaId.Wszystkie(mod.Types).ToList();
        var metody = typy.SelectMany(t => t.Methods).ToList();

        // ---- 1. Decyzje ----
        var pola = new List<FieldDefinition>();
        foreach (var t in typy)
            foreach (var f in t.Fields)
            {
                var s = AnalizaId.Pole(f);
                if ((AnalizaId.Ushort(f.FieldType) && Poszerz(s)) || (AnalizaId.UshortTab(f.FieldType) && PoszerzTab(s))) pola.Add(f);
            }

        var parametry = new HashSet<ParameterDefinition>();
        var zwroty = new HashSet<MethodDefinition>();
        var zmienne = new List<VariableDefinition>();
        foreach (var m in metody)
        {
            for (int i = 0; i < m.Parameters.Count; i++)
            {
                var t = m.Parameters[i].ParameterType; var s = AnalizaId.Param(m, i);
                if ((AnalizaId.Ushort(t) && Poszerz(s)) || (AnalizaId.UshortTab(t) && PoszerzTab(s))) parametry.Add(m.Parameters[i]);
            }
            var r = AnalizaId.Zwrot(m);
            if ((AnalizaId.Ushort(m.ReturnType) && Poszerz(r)) || (AnalizaId.UshortTab(m.ReturnType) && PoszerzTab(r))) zwroty.Add(m);
            if (m.HasBody)
                foreach (var v in m.Body.Variables)
                {
                    var s = AnalizaId.Zmienna(m, v.Index);
                    if ((AnalizaId.Ushort(v.VariableType) && Poszerz(s)) || (AnalizaId.UshortTab(v.VariableType) && PoszerzTab(s))) zmienne.Add(v);
                }
        }

        // Odwołania (MemberRef, np. przez typ generyczny) do definicji z tego samego modułu – muszą zgadzać się z definicją.
        var refyMetod = new Dictionary<MethodDefinition, List<MethodReference>>();
        var refyPol = new Dictionary<FieldDefinition, List<FieldReference>>();
        foreach (var m in metody.Where(x => x.HasBody))
            foreach (var i in m.Body.Instructions)
            {
                if (i.Operand is MethodReference mr && !(mr is MethodDefinition))
                {
                    var d = Rozwiaz(mr);
                    if (d != null && d.Module == mod) { if (!refyMetod.TryGetValue(d, out var l)) refyMetod[d] = l = new List<MethodReference>(); l.Add(mr); }
                }
                else if (i.Operand is FieldReference fr && !(fr is FieldDefinition))
                {
                    FieldDefinition d = null;
                    try { d = fr.Resolve(); } catch { }
                    if (d != null && d.Module == mod) { if (!refyPol.TryGetValue(d, out var l)) refyPol[d] = l = new List<FieldReference>(); l.Add(fr); }
                }
            }
        // Stare typy definicji (do synchronizacji odwołań po zmianach typów kolekcji).
        var stareMetod = refyMetod.Keys.ToDictionary(d => d, d => d.Parameters.Select(p => p.ParameterType.FullName).Concat(new[] { d.ReturnType.FullName }).ToArray());
        var starePol = refyPol.Keys.ToDictionary(d => d, d => d.FieldType.FullName);
        // Jeśli przepływ trafił w odwołanie, poszerzamy definicję (i odwrotnie – przy zapisie zmian).
        foreach (var kv in refyMetod)
            foreach (var r in kv.Value)
            {
                for (int k = 0; k < r.Parameters.Count && k < kv.Key.Parameters.Count; k++)
                {
                    var t = r.Parameters[k].ParameterType; var s = AnalizaId.Param(r, k);
                    if ((AnalizaId.Ushort(t) && Poszerz(s)) || (AnalizaId.UshortTab(t) && PoszerzTab(s))) parametry.Add(kv.Key.Parameters[k]);
                }
                var z = AnalizaId.Zwrot(r);
                if ((AnalizaId.Ushort(r.ReturnType) && Poszerz(z)) || (AnalizaId.UshortTab(r.ReturnType) && PoszerzTab(z))) zwroty.Add(kv.Key);
            }
        foreach (var kv in refyPol)
            foreach (var r in kv.Value)
            {
                var s = AnalizaId.Pole(r);
                if (((AnalizaId.Ushort(r.FieldType) && Poszerz(s)) || (AnalizaId.UshortTab(r.FieldType) && PoszerzTab(s))) && !pola.Contains(kv.Key)) pola.Add(kv.Key);
            }

        // Spójność nadpisań, implementacji interfejsów i delegatów: cała rodzina musi mieć ten sam typ parametru/zwrotu.
        var rodziny = RodzinyWirtualne(metody);
        bool zmiana = true;
        while (zmiana)
        {
            zmiana = false;
            foreach (var rodzina in rodziny)
            {
                var wzor = rodzina[0];
                int n = rodzina.Min(m => m.Parameters.Count);
                for (int i = 0; i < n; i++)
                    if (rodzina.Any(m => parametry.Contains(m.Parameters[i])))
                        foreach (var m in rodzina) if (AnalizaId.Ushort(m.Parameters[i].ParameterType) || AnalizaId.UshortTab(m.Parameters[i].ParameterType)) if (parametry.Add(m.Parameters[i])) zmiana = true;
                if (rodzina.Any(zwroty.Contains)) foreach (var m in rodzina) if (zwroty.Add(m)) zmiana = true;
            }
        }

        // Odwołania do pól i metod z innych modułów (np. mod → gra), których sygnatura się zmienia.
        var obcePola = new HashSet<FieldReference>();
        var obceParametry = new List<KeyValuePair<MethodReference, int>>();
        var obceZwroty = new HashSet<MethodReference>();
        foreach (var m in metody.Where(x => x.HasBody))
            foreach (var i in m.Body.Instructions)
            {
                // Składowe zestawów systemowych (SerializationInfo.GetUInt16, BinaryWriter.Write(ushort)…) zostają bez zmian –
                // wartość uint na stosie i tak pasuje do parametru ushort. Wyjątek: UInt16.TryParse/Parse (→ UInt32).
                if (i.Operand is MemberReference sys && Systemowy(sys) && !(sys.DeclaringType.MetadataType == MetadataType.UInt16)) continue;
                if (i.Operand is FieldReference fr && !(fr is FieldDefinition))
                {
                    var s = AnalizaId.Pole(fr);
                    if ((AnalizaId.Ushort(fr.FieldType) && Poszerz(s)) || (AnalizaId.UshortTab(fr.FieldType) && PoszerzTab(s))) obcePola.Add(fr);
                }
                else if (i.Operand is MethodReference mr && !(mr is MethodDefinition) && !a.NaszeArray16(mr.DeclaringType))
                {
                    for (int k = 0; k < mr.Parameters.Count; k++)
                    {
                        var t = mr.Parameters[k].ParameterType; var s = AnalizaId.Param(mr, k);
                        if ((AnalizaId.Ushort(t) && Poszerz(s)) || (AnalizaId.UshortTab(t) && PoszerzTab(s))) obceParametry.Add(new KeyValuePair<MethodReference, int>(mr, k));
                    }
                    var r = AnalizaId.Zwrot(mr);
                    if ((AnalizaId.Ushort(mr.ReturnType) && Poszerz(r)) || (AnalizaId.UshortTab(mr.ReturnType) && PoszerzTab(r))) obceZwroty.Add(mr);
                }
            }

        // Instrukcje do zmiany.
        // Tylko instrukcje z tego modułu (analiza bywa wspólna dla kilku DLL jednego moda).
        var moje = new HashSet<Instruction>(metody.Where(x => x.HasBody).SelectMany(x => x.Body.Instructions));
        // Rzutowanie usuwamy, gdy jego wynik trafia do poszerzanego miejsca albo prosto do Array16→Array32 (korzeń).
        // Tylko rzutowania conv.*2 – nigdy wywołania (odczyty serializera też mają konsumentów).
        var nopy = a.Konsumenci.Where(k => moje.Contains(k.Key) && k.Key.OpCode.Code.ToString().StartsWith("Conv_") && k.Value.Any(s => s == AnalizaId.Korzen || Poszerz(s))).Select(k => k.Key).ToList();
        // (object)numer i (ushort)obiekt dla numerów: box/unbox.any uint32.
        var pudelka = a.Pudelka.Where(k => moje.Contains(k.Key) && k.Value.Any(Poszerz)).Select(k => k.Key)
            .Concat(a.Konsumenci.Where(k => moje.Contains(k.Key) && k.Key.OpCode.Code == Code.Unbox_Any && k.Value.Any(s => s == AnalizaId.Korzen || Poszerz(s))).Select(k => k.Key)).ToList();
        var newarry = a.Konsumenci.Where(k => moje.Contains(k.Key) && k.Key.OpCode.Code == Code.Newarr && ((TypeReference)k.Key.Operand).MetadataType == MetadataType.UInt16 && k.Value.Any(PoszerzTab)).Select(k => k.Key)
            .Concat(a.NoweTablice.Where(k => moje.Contains(k.Key) && PoszerzTab(k.Value)).Select(k => k.Key)).Distinct().ToList();
        var kolekcje = DecyzjeKolekcji(typy, metody, moje, u32);
        var tablice = a.Tablice.Where(k => moje.Contains(k.Key) && k.Value.Any(PoszerzTab)).Select(k => k.Key).ToList();
        var adresy = a.Adresy.Where(k => moje.Contains(k.Key) && k.Value.Any(Poszerz)).Select(k => k.Key).ToList();

        // Delegaty z innych modułów (np. Func<ushort,…>) przypięte do metod, które zmieniają sygnaturę – do obejrzenia.
        foreach (var d in delegatyObce)
            if ((zwroty.Contains(d.Key) || d.Key.Parameters.Any(parametry.Contains)) && !d.Value.Contains("`"))
                Bledy.Add("Obcy delegat " + d.Value + " do metody ze zmienioną sygnaturą: " + AnalizaId.Klucz(d.Key));
        // Kolekcje generyczne z ushort, do których trafia nasz numer – obcięłyby go.
        foreach (var g in a.GenerykiUshort)
            if (g.Value.Any(Poszerz)) Bledy.Add("Numer trafia do kolekcji generycznej z ushort: " + g.Key);

        // ---- 2. Zmiany ----
        // Odwołania do poszerzanych definicji z tego modułu – te same zmiany (najpierw, póki definicje mają stare typy).
        foreach (var kv in refyMetod)
        {
            var d = kv.Key;
            foreach (var r in kv.Value)
            {
                for (int k = 0; k < r.Parameters.Count && k < d.Parameters.Count; k++)
                    if (parametry.Contains(d.Parameters[k]) && (AnalizaId.Ushort(r.Parameters[k].ParameterType) || AnalizaId.UshortTab(r.Parameters[k].ParameterType)))
                        r.Parameters[k].ParameterType = Szerszy(r.Parameters[k].ParameterType, u32);
                if (zwroty.Contains(d) && (AnalizaId.Ushort(r.ReturnType) || AnalizaId.UshortTab(r.ReturnType))) r.ReturnType = Szerszy(r.ReturnType, u32);
            }
        }
        foreach (var kv in refyPol)
            if (pola.Contains(kv.Key))
                foreach (var r in kv.Value)
                    if (AnalizaId.Ushort(r.FieldType) || AnalizaId.UshortTab(r.FieldType)) r.FieldType = Szerszy(r.FieldType, u32);

        foreach (var f in pola) f.FieldType = Szerszy(f.FieldType, u32);
        foreach (var p in parametry) p.ParameterType = Szerszy(p.ParameterType, u32);
        foreach (var m in zwroty) m.ReturnType = Szerszy(m.ReturnType, u32);
        foreach (var v in zmienne) v.VariableType = Szerszy(v.VariableType, u32);
        foreach (var fr in obcePola) fr.FieldType = Szerszy(fr.FieldType, u32);
        foreach (var kv in obceParametry)
        {
            kv.Key.Parameters[kv.Value].ParameterType = Szerszy(kv.Key.Parameters[kv.Value].ParameterType, u32);
            // UInt16.TryParse(string, out numer) → UInt32.TryParse.
            if (kv.Key.DeclaringType.MetadataType == MetadataType.UInt16 && !kv.Key.HasThis) kv.Key.DeclaringType = u32;
        }
        foreach (var mr in obceZwroty) mr.ReturnType = Szerszy(mr.ReturnType, u32);
        ZmienionychOdwolan = obcePola.Count + obceParametry.Count + obceZwroty.Count;
        foreach (var t in typy)
            foreach (var prop in t.Properties)
            {
                if (prop.GetMethod != null && zwroty.Contains(prop.GetMethod)) prop.PropertyType = prop.GetMethod.ReturnType;
                else if (prop.SetMethod != null && prop.SetMethod.Parameters.Count > 0 && parametry.Contains(prop.SetMethod.Parameters.Last()))
                    prop.PropertyType = prop.SetMethod.Parameters.Last().ParameterType;
            }

        foreach (var z in kolekcje) z();
        int interf = InterfejsyTypow(typy, u32);
        if (interf > 0) Raport.Add("Interfejsy generyczne typów (iteratory itp.): " + interf);
        // Odwołania (MemberRef, np. na instancji typu generycznego) do definicji, której typ kolekcji się zmienił.
        foreach (var kv in refyMetod)
        {
            var d = kv.Key; var stare = stareMetod[d];
            foreach (var r in kv.Value)
            {
                for (int k = 0; k < r.Parameters.Count && k < d.Parameters.Count; k++)
                    if (d.Parameters[k].ParameterType.FullName != stare[k] && r.Parameters[k].ParameterType.FullName == stare[k])
                        r.Parameters[k].ParameterType = d.Parameters[k].ParameterType;
                if (d.ReturnType.FullName != stare[stare.Length - 1] && r.ReturnType.FullName == stare[stare.Length - 1]) r.ReturnType = d.ReturnType;
            }
        }
        foreach (var kv in refyPol)
            foreach (var r in kv.Value)
                if (kv.Key.FieldType.FullName != starePol[kv.Key] && r.FieldType.FullName == starePol[kv.Key]) r.FieldType = kv.Key.FieldType;
        if (kolekcje.Count > 0) PoprawOperandyTypow(metody.Where(x => x.HasBody));
        foreach (var i in nopy) Rzutowanie16.Usun(i);
        foreach (var i in pudelka) i.Operand = u32;
        if (pudelka.Count > 0) Raport.Add("box/unbox numerów → uint32: " + pudelka.Count);
        int onNumber = 0;
        foreach (var kv in a.OnNumber)
        {
            if (!moje.Contains(kv.Key) || !kv.Value.Any(Poszerz)) continue;
            var old = (MethodReference)kv.Key.Operand;
            var wide = new MethodReference(old.Name, old.ReturnType, u32) { HasThis = true };
            foreach (var p in old.Parameters) wide.Parameters.Add(new ParameterDefinition(p.ParameterType.MetadataType == MetadataType.UInt16 ? u32 : p.ParameterType));
            kv.Key.Operand = wide; onNumber++;
        }
        if (onNumber > 0) Raport.Add("UInt16.Equals/CompareTo/ToString on numbers -> UInt32: " + onNumber);
        foreach (var i in newarry) i.Operand = u32;
        foreach (var i in tablice)
            switch (i.OpCode.Code)
            {
                case Code.Ldelem_U2: case Code.Ldelem_I2: i.OpCode = OpCodes.Ldelem_U4; break;
                case Code.Stelem_I2: i.OpCode = OpCodes.Stelem_I4; break;
                case Code.Ldelem_Any: case Code.Stelem_Any: case Code.Ldelema: i.Operand = u32; break;
            }
        foreach (var i in adresy)
            switch (i.OpCode.Code)
            {
                case Code.Ldind_U2: case Code.Ldind_I2: i.OpCode = OpCodes.Ldind_U4; break;
                case Code.Stind_I2: i.OpCode = OpCodes.Stind_I4; break;
                case Code.Ldobj: case Code.Stobj: i.Operand = u32; break;
            }

        // Przeciążenia, które po poszerzeniu mają identyczną sygnaturę (np. TM:PE ToVehicle(ushort) i ToVehicle(uint)):
        // poszerzona wersja dostaje nową nazwę (wywołania wskazują metodę tokenem, więc działają dalej).
        foreach (var t in typy)
            foreach (var g in t.Methods.GroupBy(x => x.Name + "|" + x.GenericParameters.Count + "|" + x.ReturnType.FullName + "|" + string.Join(",", x.Parameters.Select(p => p.ParameterType.FullName).ToArray())).Where(g => g.Count() > 1))
                foreach (var m in g.Where(x => x.Parameters.Any(parametry.Contains) || zwroty.Contains(x)).Take(g.Count() - 1))
                {
                    if (m.IsVirtual) { Bledy.Add("Duplikat metody wirtualnej po poszerzeniu: " + AnalizaId.Klucz(m)); continue; }
                    m.Name += "_LBG";
                    Raport.Add("Zmieniona nazwa duplikatu: " + t.Name + "." + m.Name);
                }
        int array = ZamienArray16(typy);
        int ujedn = UjednolicGeneryki(metody, u32);
        if (ujedn > 0) Raport.Add("Ujednolicone typy w lambdach/LINQ: " + ujedn);
        Zmian = pola.Count + parametry.Count + zwroty.Count + zmienne.Count + nopy.Count + newarry.Count + tablice.Count + adresy.Count + array + onNumber + ZmienionychOdwolan + kolekcje.Count;
        if (kolekcje.Count > 0) Raport.Add("Kolekcje generyczne <ushort> → <uint>: " + kolekcje.Count + " zmian (" + kolekcjeOpis + ")");

        if (ZmienionychOdwolan > 0) Raport.Add("Odwołania do innych modułów: " + ZmienionychOdwolan);
        Raport.Add("Pola: " + pola.Count + " (" + string.Join(", ", pola.Select(f => f.DeclaringType.Name + "." + f.Name).ToArray()) + ")");
        Raport.Add("Parametry: " + parametry.Count + ", zwroty: " + zwroty.Count + ", zmienne: " + zmienne.Count);
        Raport.Add("Usunięte rzutowania: " + nopy.Count + ", newarr: " + newarry.Count + ", dostępy do tablic: " + tablice.Count + ", przez adres: " + adresy.Count);
        Raport.Add("Array16<" + string.Join(",", a.TypyElementow.ToArray()) + "> → Array32: " + array + " odwołań/typów");
    }

    // ---------- Kolekcje generyczne z numerami: FastList<ushort>, HashSet<ushort>, Dictionary<ushort,…> → <uint> ----------
    private string kolekcjeOpis = "";

    // Nowy typ miejsca (kolekcja / tablica kolekcji / byref, także zagnieżdżone): argument ushort → uint tam,
    // gdzie element kolekcji niesie numer. Zwraca ten sam obiekt, jeśli nic się nie zmienia.
    private TypeReference Nowy(TypeReference t, string slot, TypeReference u32)
    {
        if (slot == null || t == null) return t;
        if (t is ByReferenceType br) { var e = Nowy(br.ElementType, slot, u32); return e == br.ElementType ? t : new ByReferenceType(e); }
        if (t is ArrayType at)
        {
            var el = AnalizaId.Element(slot);
            TypeReference e = at.ElementType.MetadataType == MetadataType.UInt16 ? (Poszerz(el) ? u32 : at.ElementType) : Nowy(at.ElementType, el, u32);
            return e == at.ElementType ? t : new ArrayType(e, at.Rank);
        }
        if (!(t is GenericInstanceType g) || g.ElementType.Name == "Array16`1") return t;
        var args = new List<TypeReference>();
        bool zm = false;
        for (int p = 0; p < g.GenericArguments.Count; p++)
        {
            var x = g.GenericArguments[p]; var e = AnalizaId.ElementKolekcji(slot, p);
            var n = x.MetadataType == MetadataType.UInt16 ? (Poszerz(e) ? u32 : x) : (x is GenericInstanceType || x is ArrayType) ? Nowy(x, e, u32) : x;
            if (n != x) zm = true;
            args.Add(n);
        }
        if (!zm) return t;
        var w = new GenericInstanceType(g.ElementType);
        foreach (var x in args) w.GenericArguments.Add(x);
        return w;
    }

    internal static bool Systemowy(MemberReference m)
    {
        var s = m.DeclaringType?.Scope;
        string n = s is AssemblyNameReference an ? an.Name : s is ModuleDefinition md ? md.Assembly?.Name.Name : null;
        return n != null && (n == "mscorlib" || n == "netstandard" || n.StartsWith("System") || n.StartsWith("UnityEngine") || n.StartsWith("Mono."));
    }

    private static bool KolLubTab(TypeReference t) => AnalizaId.Kolekcja(t) || AnalizaId.TablicaKolekcji(t);

    // Nowe odwołanie do składowej typu kolekcji (deklarujący typ z poszerzonymi argumentami).
    private static MethodReference NaTypie(MethodReference mr, TypeReference typ)
    {
        if (mr is GenericInstanceMethod gim)
        {
            var nowa = new GenericInstanceMethod(NaTypie(gim.ElementMethod, typ));
            foreach (var x in gim.GenericArguments) nowa.GenericArguments.Add(x);
            return nowa;
        }
        var m = new MethodReference(mr.Name, mr.ReturnType, typ) { HasThis = mr.HasThis, ExplicitThis = mr.ExplicitThis, CallingConvention = mr.CallingConvention };
        foreach (var gp in mr.GenericParameters) m.GenericParameters.Add(new GenericParameter(gp.Name, m));
        foreach (var p in mr.Parameters) m.Parameters.Add(new ParameterDefinition(p.ParameterType));
        return m;
    }

    private readonly Dictionary<Instruction, MethodDefinition> metodaInstrukcji = new Dictionary<Instruction, MethodDefinition>();
    private readonly Dictionary<MethodDefinition, Dictionary<string, TypeReference>> mapyMetod = new Dictionary<MethodDefinition, Dictionary<string, TypeReference>>();

    private List<Action> DecyzjeKolekcji(List<TypeDefinition> typy, List<MethodDefinition> metody, HashSet<Instruction> moje, TypeReference u32)
    {
        foreach (var m in metody.Where(x => x.HasBody)) foreach (var i in m.Body.Instructions) metodaInstrukcji[i] = m;
        var zmiany = new List<Action>();
        int nPol = 0, nPar = 0, nZm = 0, nRef = 0, nIns = 0;
        foreach (var t in typy)
            foreach (var f in t.Fields.Where(x => KolLubTab(x.FieldType)))
            {
                var nowy = Nowy(f.FieldType, AnalizaId.Pole(f), u32);
                if (nowy == f.FieldType) continue;
                var ff = f; zmiany.Add(() => ff.FieldType = nowy); nPol++;
            }
        foreach (var m in metody)
        {
            for (int k = 0; k < m.Parameters.Count; k++)
            {
                var par = m.Parameters[k];
                if (!KolLubTab(par.ParameterType)) continue;
                var nowy = Nowy(par.ParameterType, AnalizaId.Param(m, k), u32);
                if (nowy == par.ParameterType) continue;
                zmiany.Add(() => par.ParameterType = nowy); nPar++;
            }
            if (KolLubTab(m.ReturnType))
            {
                var nowy = Nowy(m.ReturnType, AnalizaId.Zwrot(m), u32);
                if (nowy != m.ReturnType) { var mm = m; zmiany.Add(() => mm.ReturnType = nowy); nPar++; }
            }
            if (!m.HasBody) continue;
            foreach (var v in m.Body.Variables.Where(x => KolLubTab(x.VariableType)))
            {
                var nowy = Nowy(v.VariableType, AnalizaId.Zmienna(m, v.Index), u32);
                if (nowy == v.VariableType) continue;
                var vv = v; zmiany.Add(() => vv.VariableType = nowy); nZm++;
            }
        }
        foreach (var i in moje)
        {
            // Składowe samej kolekcji (Add, Contains, m_buffer, Enumerator.get_Current, Item1…): deklarujący typ wg obiektu.
            if (a.NaKolekcji.TryGetValue(i, out var obiekty) || (i.OpCode.Code == Code.Newobj && i.Operand is MethodReference nm && AnalizaId.Kolekcja(nm.DeclaringType)))
            {
                var decl = i.Operand is MethodReference m0 ? m0.DeclaringType : ((FieldReference)i.Operand).DeclaringType;
                if (!(decl is GenericInstanceType)) continue;
                IEnumerable<string> zrodla = obiekty ?? Enumerable.Empty<string>();
                if (i.OpCode.Code == Code.Newobj && a.Konsumenci.TryGetValue(i, out var kons)) zrodla = zrodla.Concat(kons);
                TypeReference typ = decl;
                foreach (var o in zrodla) { typ = Nowy(decl, o, u32); if (typ != decl) break; }
                if (typ == decl) continue;
                var ii = i;
                if (i.Operand is MethodReference mr) { var nowa = NaTypie(mr, typ); zmiany.Add(() => { if (ii.Operand is GenericInstanceMethod) { } ii.Operand = nowa; }); }
                else { var fr = (FieldReference)i.Operand; var nowe = new FieldReference(fr.Name, fr.FieldType, typ); zmiany.Add(() => ii.Operand = nowe); }
                nIns++;
                continue;
            }
            if (i.OpCode.Code == Code.Newarr && AnalizaId.Kolekcja((TypeReference)i.Operand) && a.Konsumenci.TryGetValue(i, out var k2))
            {
                var el = (TypeReference)i.Operand;
                var tab = new ArrayType(el);
                TypeReference nowy = null;
                foreach (var o in k2) { var n = Nowy(tab, o, u32); if (n != tab) { nowy = ((ArrayType)n).ElementType; break; } }
                if (nowy == null) continue;
                var ii = i;
                zmiany.Add(() => ii.Operand = nowy); nIns++;
                continue;
            }
            // Odwołania do pól/metod (innych modułów lub generycznych) z kolekcją w sygnaturze (bez zestawów systemowych).
            if (i.Operand is MemberReference sysm && Systemowy(sysm)) continue;
            if (i.Operand is FieldReference fr2 && !(fr2 is FieldDefinition) && KolLubTab(fr2.FieldType))
            {
                var nowy = Nowy(fr2.FieldType, AnalizaId.Pole(fr2), u32);
                if (nowy != fr2.FieldType) { zmiany.Add(() => fr2.FieldType = nowy); nRef++; }
            }
            else if (i.Operand is MethodReference mr2 && !(mr2 is MethodDefinition) && !AnalizaId.Kolekcja(mr2.DeclaringType))
            {
                for (int k = 0; k < mr2.Parameters.Count; k++)
                {
                    var par = mr2.Parameters[k];
                    if (!KolLubTab(par.ParameterType)) continue;
                    var nowy = Nowy(par.ParameterType, AnalizaId.Param(mr2, k), u32);
                    if (nowy != par.ParameterType) { zmiany.Add(() => par.ParameterType = nowy); nRef++; }
                }
                if (KolLubTab(mr2.ReturnType))
                {
                    var nowy = Nowy(mr2.ReturnType, AnalizaId.Zwrot(mr2), u32);
                    if (nowy != mr2.ReturnType) { zmiany.Add(() => mr2.ReturnType = nowy); nRef++; }
                }
            }
        }
        // Metody generyczne (ValueTuple.Create<ushort,…>, Enumerable.Contains<ushort>, ToArray<Queue<ushort>>…): argumenty wg V_g.
        foreach (var kv in a.MetodyGeneryczne)
        {
            if (!moje.Contains(kv.Key) || !(kv.Key.Operand is GenericInstanceMethod gim)) continue;
            var nowe = new Dictionary<int, TypeReference>();
            for (int g = 0; g < gim.GenericArguments.Count; g++)
            {
                var ga = gim.GenericArguments[g]; var v = kv.Value + "#" + g;
                if (ga.MetadataType == MetadataType.UInt16) { if (Poszerz(v)) nowe[g] = u32; }
                else { var n = Nowy(ga, v, u32); if (n != ga) nowe[g] = n; }
            }
            if (nowe.Count == 0) continue;
            var ii = kv.Key;
            // Typy parametrów przed/po (np. Func<Dictionary<ushort,uint>,string> → Func<Dictionary<uint,uint>,string>) –
            // UjednolicGeneryki podmieni je w metodzie (delegaty, pola cache, lambdy).
            if (metodaInstrukcji.TryGetValue(ii, out var wlasciciel))
            {
                var stareArgs = gim.GenericArguments.ToList();
                var noweArgs = stareArgs.Select((x, g) => nowe.TryGetValue(g, out var t) ? t : x).ToList();
                var targs = (gim.DeclaringType as GenericInstanceType)?.GenericArguments;
                if (!mapyMetod.TryGetValue(wlasciciel, out var mp)) mapyMetod[wlasciciel] = mp = new Dictionary<string, TypeReference>();
                foreach (var p in gim.ElementMethod.Parameters)
                    Pary(AnalizaId.Inst(p.ParameterType, stareArgs, targs), AnalizaId.Inst(p.ParameterType, noweArgs, targs), mp);
            }
            zmiany.Add(() =>
            {
                var akt = (GenericInstanceMethod)ii.Operand;
                var w = new GenericInstanceMethod(akt.ElementMethod);
                for (int g = 0; g < akt.GenericArguments.Count; g++) w.GenericArguments.Add(nowe.TryGetValue(g, out var t) ? t : akt.GenericArguments[g]);
                ii.Operand = w;
            });
            nIns++;
        }
        foreach (var t in typy)
            foreach (var prop in t.Properties.Where(x => KolLubTab(x.PropertyType)))
            {
                var pp = prop;
                zmiany.Add(() => { if (pp.GetMethod != null) pp.PropertyType = pp.GetMethod.ReturnType; });
            }
        kolekcjeOpis = "pola " + nPol + ", parametry/zwroty " + nPar + ", zmienne " + nZm + ", odwołania " + nRef + ", instrukcje " + nIns;
        return zmiany;
    }


    // Typy implementujące IEnumerable<ushort>/IEnumerator<ushort> (iteratory yield itp.): interfejsy wg miejsca TI:<typ>,
    // a jawne implementacje (.override IEnumerator<ushort>::get_Current) na nowy typ interfejsu.
    private int InterfejsyTypow(List<TypeDefinition> typy, TypeReference u32)
    {
        int ile = 0;
        foreach (var t in typy.Where(x => x.HasInterfaces))
        {
            var mapa = new Dictionary<string, TypeReference>();
            var slot = AnalizaId.NazwaSlotuInterfejsow(t);
            foreach (var ii in t.Interfaces)
            {
                if (!AnalizaId.Kolekcja(ii.InterfaceType)) continue;
                var nowy = Nowy(ii.InterfaceType, slot, u32);
                if (nowy == ii.InterfaceType) continue;
                mapa[ii.InterfaceType.FullName] = nowy;
                ii.InterfaceType = nowy;
                ile++;
            }
            if (mapa.Count == 0) continue;
            foreach (var m in t.Methods)
                for (int k = 0; k < m.Overrides.Count; k++)
                    if (mapa.TryGetValue(m.Overrides[k].DeclaringType.FullName, out var nt)) m.Overrides[k] = NaTypie(m.Overrides[k], nt);
        }
        return ile;
    }

    // ---------- Ujednolicenie typów generycznych w metodzie (lambdy, delegaty Func/Action, łańcuchy LINQ) ----------
    // Po poszerzeniu celu delegata albo miejsca, do którego trafia wynik metody generycznej, w metodzie zostają typy
    // w starej wersji (Func<ushort,bool>, Select<int,Queue<ushort>>…). Mapa stary→nowy typ i podstawienie w całej metodzie
    // oraz w wygenerowanych przez kompilator składowych (lambdy, pola cache).
    private static string Rowny(string s) => s.Replace("System.UInt16", "System.UInt32");
    private static int IleUInt32(string s) { int n = 0, k = 0; while ((k = s.IndexOf("System.UInt32", k, StringComparison.Ordinal)) >= 0) { n++; k++; } return n; }

    private static TypeReference Inst(TypeReference t, IList<TypeReference> margs, IList<TypeReference> targs)
    {
        if (t is GenericParameter gp)
        {
            var l = gp.Type == GenericParameterType.Method ? margs : targs;
            return l != null && gp.Position < l.Count ? l[gp.Position] : t;
        }
        if (t is ByReferenceType br) return new ByReferenceType(Inst(br.ElementType, margs, targs));
        if (t is ArrayType at) return new ArrayType(Inst(at.ElementType, margs, targs), at.Rank);
        if (t is GenericInstanceType g)
        {
            var n = new GenericInstanceType(g.ElementType);
            foreach (var x in g.GenericArguments) n.GenericArguments.Add(Inst(x, margs, targs));
            return n;
        }
        return t;
    }

    private static TypeReference Subst(TypeReference t, Dictionary<string, TypeReference> mapa)
    {
        if (t == null) return null;
        if (mapa.TryGetValue(t.FullName, out var n)) return n;
        if (t is ByReferenceType br) { var e = Subst(br.ElementType, mapa); return e == br.ElementType ? t : new ByReferenceType(e); }
        if (t is ArrayType at) { var e = Subst(at.ElementType, mapa); return e == at.ElementType ? t : new ArrayType(e, at.Rank); }
        if (t is GenericInstanceType g)
        {
            var args = g.GenericArguments.Select(x => Subst(x, mapa)).ToList();
            if (args.SequenceEqual(g.GenericArguments)) return t;
            var w = new GenericInstanceType(g.ElementType);
            foreach (var x in args) w.GenericArguments.Add(x);
            return w;
        }
        return t;
    }

    // Pary typów różniących się tylko ushort→uint (strukturalnie): Queue<ushort>[] / Queue<uint>[] → też Queue<ushort> → Queue<uint>.
    private static void Pary(TypeReference stary, TypeReference nowy, Dictionary<string, TypeReference> mapa)
    {
        if (stary.FullName == nowy.FullName || Rowny(stary.FullName) != Rowny(nowy.FullName) || IleUInt32(nowy.FullName) <= IleUInt32(stary.FullName)) return;
        if (stary.MetadataType == MetadataType.UInt16) return; // samego ushort nie podmieniamy w całej metodzie
        mapa[stary.FullName] = nowy;
        if (stary is ArrayType a1 && nowy is ArrayType a2) Pary(a1.ElementType, a2.ElementType, mapa);
        if (stary is ByReferenceType b1 && nowy is ByReferenceType b2) Pary(b1.ElementType, b2.ElementType, mapa);
        if (stary is GenericInstanceType g1 && nowy is GenericInstanceType g2 && g1.GenericArguments.Count == g2.GenericArguments.Count)
            for (int k = 0; k < g1.GenericArguments.Count; k++) Pary(g1.GenericArguments[k], g2.GenericArguments[k], mapa);
    }

    private static TypeReference TypCelu(MethodDefinition m, Instruction i)
    {
        switch (i.OpCode.Code)
        {
            case Code.Stfld: case Code.Stsfld: return ((FieldReference)i.Operand).FieldType;
            case Code.Stloc: case Code.Stloc_S: return ((VariableDefinition)i.Operand).VariableType;
            case Code.Stloc_0: case Code.Stloc_1: case Code.Stloc_2: case Code.Stloc_3: return m.Body.Variables[i.OpCode.Code - Code.Stloc_0].VariableType;
            case Code.Ret: return m.ReturnType;
        }
        return null;
    }

    private int UjednolicGeneryki(List<MethodDefinition> metody, TypeReference u32)
    {
        int ile = 0;
        foreach (var m in metody.Where(x => x.HasBody && x.Module == mod))
        {
            var mapa = mapyMetod.TryGetValue(m, out var mp0) ? new Dictionary<string, TypeReference>(mp0) : new Dictionary<string, TypeReference>();
            foreach (var i in m.Body.Instructions)
            {
                // (a) ldftn cel; newobj Func/Action<…>::.ctor – argumenty delegata wg (już poszerzonej) sygnatury celu.
                // Dowolny delegat generyczny (Func, Action, Predicate, Comparison, Converter…): argument j wg Invoke – parametr
                // albo zwrot typu „!j” bierze typ z odpowiedniego miejsca celu.
                if (i.OpCode.Code == Code.Newobj && i.Previous != null && (i.Previous.OpCode.Code == Code.Ldftn || i.Previous.OpCode.Code == Code.Ldvirtftn) &&
                    ((MethodReference)i.Operand).DeclaringType is GenericInstanceType d)
                {
                    var cel = (MethodReference)i.Previous.Operand;
                    MethodDefinition inv = null;
                    try { inv = d.ElementType.Resolve()?.Methods.FirstOrDefault(x => x.Name == "Invoke"); } catch { }
                    // Bez definicji (nierozwiązany System.Core): znane delegaty – Func (parametry + zwrot), Action/Predicate (parametry).
                    var n = d.ElementType.Name;
                    bool znany = n.StartsWith("Func`") || n.StartsWith("Action`") || n.StartsWith("Predicate`");
                    if (inv == null && !znany) continue;
                    if (inv != null && inv.Parameters.Count != cel.Parameters.Count) continue;
                    var nowy = new GenericInstanceType(d.ElementType);
                    bool zm = false;
                    for (int j = 0; j < d.GenericArguments.Count; j++)
                    {
                        TypeReference ocz = null;
                        if (inv == null)
                        {
                            if (j < cel.Parameters.Count) ocz = cel.Parameters[j].ParameterType;
                            else if (n.StartsWith("Func`") && j == cel.Parameters.Count) ocz = cel.ReturnType;
                        }
                        else if (inv.ReturnType is GenericParameter rg && rg.Position == j) ocz = cel.ReturnType;
                        for (int k = 0; inv != null && ocz == null && k < inv.Parameters.Count; k++)
                            if (inv.Parameters[k].ParameterType is GenericParameter pg && pg.Position == j) ocz = cel.Parameters[k].ParameterType;
                        var x = d.GenericArguments[j];
                        // Tylko poszerzenie (więcej uint w typie celu) – nigdy uint → ushort.
                        if (ocz != null && x.FullName != ocz.FullName && Rowny(x.FullName) == Rowny(ocz.FullName) && IleUInt32(ocz.FullName) > IleUInt32(x.FullName)) { nowy.GenericArguments.Add(ocz); zm = true; }
                        else nowy.GenericArguments.Add(x);
                    }
                    if (zm) mapa[d.FullName] = nowy;
                }
                // (b) wynik metody generycznej (ToArray<T>, Select<…>) zapisany do miejsca o poszerzonym typie.
                if (i.Previous != null && (i.Previous.OpCode.Code == Code.Call || i.Previous.OpCode.Code == Code.Callvirt) && i.Previous.Operand is GenericInstanceMethod gim)
                {
                    var cel = TypCelu(m, i);
                    if (cel == null) continue;
                    var zwrot = Inst(gim.ElementMethod.ReturnType, gim.GenericArguments, (gim.DeclaringType as GenericInstanceType)?.GenericArguments);
                    Pary(zwrot, cel, mapa);
                }
            }
            var dbg = Environment.GetEnvironmentVariable("LBG_DEBUG");
            if (!string.IsNullOrEmpty(dbg) && m.Name.Contains(dbg))
            {
                Console.WriteLine("DEBUG " + AnalizaId.Klucz(m) + " mapa: " + string.Join(" ; ", mapa.Select(kv => kv.Key + " => " + kv.Value.FullName).ToArray()));
                foreach (var i in m.Body.Instructions.Where(x => x.OpCode.Code == Code.Newobj))
                    Console.WriteLine("   newobj " + ((MethodReference)i.Operand).DeclaringType.FullName + " prev=" + i.Previous?.OpCode + " " + (i.Previous?.Operand as MethodReference)?.Parameters.FirstOrDefault()?.ParameterType.FullName);
            }
            if (mapa.Count == 0) continue;
            ile += Podstaw(m, mapa, u32, new HashSet<MethodDefinition>());
        }
        return ile;
    }

    private int Podstaw(MethodDefinition m, Dictionary<string, TypeReference> mapa, TypeReference u32, HashSet<MethodDefinition> byly)
    {
        if (!byly.Add(m) || !m.HasBody) return 0;
        int ile = 0;
        foreach (var v in m.Body.Variables) { var n = Subst(v.VariableType, mapa); if (n != v.VariableType) { v.VariableType = n; ile++; } }
        foreach (var i in m.Body.Instructions)
        {
            switch (i.Operand)
            {
                case TypeReference t:
                {
                    var n = Subst(t, mapa); if (n != t) { i.Operand = n; ile++; }
                    break;
                }
                case FieldReference f:
                {
                    if (f is FieldDefinition fd)
                    {
                        // Pole wygenerowane przez kompilator (cache delegata).
                        if (fd.Name.StartsWith("<")) { var n = Subst(fd.FieldType, mapa); if (n != fd.FieldType) { fd.FieldType = n; ile++; } }
                    }
                    else
                    {
                        var nt = Subst(f.FieldType, mapa); var nd = Subst(f.DeclaringType, mapa);
                        if (nt != f.FieldType || nd != f.DeclaringType)
                        {
                            // Pole cache lambdy w klasie generycznej (<>c<T>.<>9__24_0): definicja też dostaje nowy typ (wg wzoru zmian).
                            FieldDefinition def = null;
                            try { def = f.Resolve(); } catch { }
                            if (def != null && def.Module == mod && def.Name.StartsWith("<")) def.FieldType = Wzoruj(def.FieldType, f.FieldType, nt, u32);
                            i.Operand = new FieldReference(f.Name, nt, nd);
                            ile++;
                        }
                    }
                    break;
                }
                case MethodReference mr:
                {
                    if (mr is MethodDefinition md)
                    {
                        // Lambda wygenerowana przez kompilator: sygnatura i ciało z tą samą mapą.
                        if (md.Name.StartsWith("<") || md.DeclaringType.Name.StartsWith("<"))
                        {
                            var n = Subst(md.ReturnType, mapa); if (n != md.ReturnType) { md.ReturnType = n; ile++; }
                            foreach (var p in md.Parameters) { var np = Subst(p.ParameterType, mapa); if (np != p.ParameterType) { p.ParameterType = np; ile++; } }
                            ile += Podstaw(md, mapa, u32, byly);
                        }
                        break;
                    }
                    var nowa = PodstawMetode(mr, mapa, u32);
                    if (nowa != mr) { i.Operand = nowa; ile++; }
                    break;
                }
            }
        }
        return ile;
    }

    // Typ definicji (z parametrami generycznymi typu) poszerzony w tych samych miejscach, w których odwołanie zmieniło ushort → uint.
    private static TypeReference Wzoruj(TypeReference def, TypeReference stary, TypeReference nowy, TypeReference u32)
    {
        if (stary.MetadataType == MetadataType.UInt16 && nowy.MetadataType == MetadataType.UInt32 && def.MetadataType == MetadataType.UInt16) return u32;
        if (def is ArrayType da && stary is ArrayType sa && nowy is ArrayType na) { var e = Wzoruj(da.ElementType, sa.ElementType, na.ElementType, u32); return e == da.ElementType ? def : new ArrayType(e, da.Rank); }
        if (def is GenericInstanceType dg && stary is GenericInstanceType sg && nowy is GenericInstanceType ng && dg.GenericArguments.Count == sg.GenericArguments.Count && sg.GenericArguments.Count == ng.GenericArguments.Count)
        {
            var args = new List<TypeReference>(); bool zm = false;
            for (int k = 0; k < dg.GenericArguments.Count; k++)
            {
                var x = Wzoruj(dg.GenericArguments[k], sg.GenericArguments[k], ng.GenericArguments[k], u32);
                if (x != dg.GenericArguments[k]) zm = true;
                args.Add(x);
            }
            if (!zm) return def;
            var w = new GenericInstanceType(dg.ElementType);
            foreach (var x in args) w.GenericArguments.Add(x);
            return w;
        }
        return def;
    }

    private static MethodReference PodstawMetode(MethodReference mr, Dictionary<string, TypeReference> mapa, TypeReference u32)
    {
        if (mr is GenericInstanceMethod gim)
        {
            var el = PodstawMetode(gim.ElementMethod, mapa, u32);
            var args = gim.GenericArguments.Select(x => Subst(x, mapa)).ToList();
            var targs = (gim.DeclaringType as GenericInstanceType)?.GenericArguments;
            // Argument ushort, który musi być uint, bo parametr (np. Func<!!0,bool>) dostał już typ z mapy.
            for (int g = 0; g < args.Count; g++)
            {
                if (args[g].MetadataType != MetadataType.UInt16) continue;
                var nowe = args.ToList(); nowe[g] = u32;
                foreach (var p in gim.ElementMethod.Parameters)
                {
                    var stary = Inst(p.ParameterType, args, targs).FullName;
                    if (mapa.TryGetValue(stary, out var cel) && Inst(p.ParameterType, nowe, targs).FullName == cel.FullName) { args = nowe; break; }
                }
            }
            if (el == gim.ElementMethod && args.SequenceEqual(gim.GenericArguments)) return mr;
            var w = new GenericInstanceMethod(el);
            foreach (var x in args) w.GenericArguments.Add(x);
            return w;
        }
        var decl = Subst(mr.DeclaringType, mapa);
        return decl == mr.DeclaringType ? mr : NaTypie(mr, decl);
    }

    // constrained./initobj/box z typem kolekcji: typ jak miejsca, z którego pochodzi adres (ldloca/ldarga/ldflda tuż przed).
    private static void PoprawOperandyTypow(IEnumerable<MethodDefinition> metody)
    {
        foreach (var m in metody)
            foreach (var i in m.Body.Instructions)
            {
                if (!(i.Operand is TypeReference op) || !(op is GenericInstanceType og) || !AnalizaId.Kolekcja(op)) continue;
                if (i.OpCode.Code != Code.Constrained && i.OpCode.Code != Code.Initobj && i.OpCode.Code != Code.Box && i.OpCode.Code != Code.Ldobj && i.OpCode.Code != Code.Stobj) continue;
                TypeReference zrodlo = null;
                for (var p = i.Previous; p != null && zrodlo == null; p = p.Previous)
                {
                    var c = p.OpCode.Code;
                    if (c == Code.Ldloca || c == Code.Ldloca_S || c == Code.Ldloc || c == Code.Ldloc_S || c == Code.Ldloc_0 || c == Code.Ldloc_1 || c == Code.Ldloc_2 || c == Code.Ldloc_3)
                    {
                        var v = p.Operand as VariableDefinition ?? m.Body.Variables[c - Code.Ldloc_0];
                        zrodlo = v.VariableType;
                    }
                    // Typy z sygnatur odwołań są „otwarte” (!0, !!0) – instancjonujemy je argumentami typu/metody.
                    else if (c == Code.Ldflda || c == Code.Ldfld || c == Code.Ldsflda)
                    {
                        var fr = (FieldReference)p.Operand;
                        zrodlo = AnalizaId.Inst(fr.FieldType, null, (fr.DeclaringType as GenericInstanceType)?.GenericArguments);
                    }
                    else if (c == Code.Call || c == Code.Callvirt)
                    {
                        var mr = (MethodReference)p.Operand;
                        zrodlo = AnalizaId.Inst(mr.ReturnType, (mr as GenericInstanceMethod)?.GenericArguments, (mr.DeclaringType as GenericInstanceType)?.GenericArguments);
                    }
                    else if (c != Code.Ldarg_0 && c != Code.Dup && c != Code.Nop) break;
                    if (i.OpCode.Code == Code.Constrained || i.OpCode.Code == Code.Initobj || i.OpCode.Code == Code.Ldobj) { if (zrodlo != null) break; }
                }
                if (zrodlo is ByReferenceType zb) zrodlo = zb.ElementType;
                if (zrodlo is GenericInstanceType zg && zg.ElementType.FullName == og.ElementType.FullName && zg.FullName != og.FullName) i.Operand = zg;
            }
    }

    // Typy z definicji gry (parametry generyczne zostają, resztę importujemy do modułu moda).
    private TypeReference Importuj(TypeReference t)
    {
        if (t.Module == mod || t.ContainsGenericParameter) return t;
        return mod.ImportReference(t);
    }

    private GenericInstanceType ZnajdzArray16(List<TypeDefinition> typy)
    {
        foreach (var t in typy)
        {
            foreach (var f in t.Fields) if (a.NaszeArray16(f.FieldType)) return (GenericInstanceType)f.FieldType;
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                foreach (var v in m.Body.Variables) if (a.NaszeArray16(v.VariableType)) return (GenericInstanceType)v.VariableType;
                foreach (var i in m.Body.Instructions)
                {
                    if (i.Operand is FieldReference fr)
                    {
                        if (a.NaszeArray16(fr.DeclaringType)) return (GenericInstanceType)fr.DeclaringType;
                        if (a.NaszeArray16(fr.FieldType)) return (GenericInstanceType)fr.FieldType;
                    }
                    if (i.Operand is MethodReference mr && a.NaszeArray16(mr.DeclaringType)) return (GenericInstanceType)mr.DeclaringType;
                }
            }
        }
        return null;
    }

    // Podmiana stałej ldc.i4 w metodach o danej nazwie; nastepny = wymagany kod następnej instrukcji (null = dowolna).
    public int ZamienStala(string typ, string metoda, int skad, int dokad, Func<Code, bool> nastepny = null)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types).Where(x => x.FullName == typ))
            foreach (var m in t.Methods.Where(x => x.Name == metoda && x.HasBody))
                foreach (var i in m.Body.Instructions)
                    if (i.OpCode.Code == Code.Ldc_I4 && (int)i.Operand == skad && (nastepny == null || i.Next != null && nastepny(i.Next.OpCode.Code)))
                    {
                        i.Operand = dokad;
                        ile++;
                    }
        if (ile == 0) Bledy.Add("Brak stałej " + skad + " w " + typ + "." + metoda);
        else Raport.Add("Stała " + typ + "." + metoda + ": " + skad + " → " + dokad + " ×" + ile);
        return ile;
    }

    private static TypeReference Szerszy(TypeReference t, TypeReference u32)
    {
        if (t is ByReferenceType br) return new ByReferenceType(Szerszy(br.ElementType, u32));
        if (t is ArrayType at) return new ArrayType(Szerszy(at.ElementType, u32));
        return t.MetadataType == MetadataType.UInt16 ? u32 : t;
    }

    private static MethodDefinition Rozwiaz(MethodReference mr)
    {
        try { return mr.Resolve(); } catch { return null; }
    }

    private static string Sygnatura(MethodReference m) =>
        m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName).ToArray()) + ")";

    // Rodziny metod, które muszą mieć identyczne typy parametrów: nadpisania klas, implementacje interfejsów
    // (jawne i po nazwie), metody przypinane do delegatów (ldftn + newobj) z Invoke delegata.
    private List<List<MethodDefinition>> RodzinyWirtualne(List<MethodDefinition> metody)
    {
        var rodzic = new Dictionary<MethodDefinition, MethodDefinition>();
        MethodDefinition Z(MethodDefinition m) { while (rodzic.TryGetValue(m, out var r) && r != m) m = r; return m; }
        void Polacz(MethodDefinition x, MethodDefinition y)
        {
            if (x == null || y == null || x.Module != mod || y.Module != mod) return;
            var rx = Z(x); var ry = Z(y);
            if (rx != ry) rodzic[rx] = ry;
        }
        var wRodzinie = new HashSet<MethodDefinition>();
        foreach (var m in metody.Where(x => x.IsVirtual))
        {
            var b = AnalizaId.Bazowa(m) == null ? null : Rozwiaz(AnalizaId.Bazowa(m));
            if (b != null && b.Module == mod) { Polacz(m, b); wRodzinie.Add(m); wRodzinie.Add(b); }
            foreach (var o in m.Overrides) { var d = Rozwiaz(o); if (d != null && d.Module == mod) { Polacz(m, d); wRodzinie.Add(m); wRodzinie.Add(d); } }
        }
        // Implementacje interfejsów po nazwie i sygnaturze (także w klasach bazowych).
        foreach (var t in AnalizaId.Wszystkie(mod.Types).Where(x => x.HasInterfaces))
            foreach (var ii in t.Interfaces)
            {
                TypeDefinition iface;
                try { iface = ii.InterfaceType.Resolve(); } catch { continue; }
                if (iface == null || iface.Module != mod) continue;
                foreach (var im in iface.Methods)
                {
                    for (var typ = t; typ != null && typ.Module == mod;)
                    {
                        var impl = typ.Methods.FirstOrDefault(x => x.IsVirtual && x.Name == im.Name && Sygnatura(x) == Sygnatura(im))
                                   ?? typ.Methods.FirstOrDefault(x => x.Overrides.Any(o => o.Name == im.Name && Rozwiaz(o) == im));
                        if (impl != null) { Polacz(impl, im); wRodzinie.Add(impl); wRodzinie.Add(im); break; }
                        TypeDefinition b = null;
                        try { b = typ.BaseType?.Resolve(); } catch { }
                        typ = b;
                    }
                }
            }
        // Delegaty: ldftn M; newobj D::.ctor → M i D.Invoke.
        foreach (var m in metody.Where(x => x.HasBody))
            foreach (var i in m.Body.Instructions)
                if (i.OpCode.Code == Code.Newobj && i.Previous != null && (i.Previous.OpCode.Code == Code.Ldftn || i.Previous.OpCode.Code == Code.Ldvirtftn))
                {
                    var cel = Rozwiaz((MethodReference)i.Previous.Operand);
                    TypeDefinition del = null;
                    try { del = ((MethodReference)i.Operand).DeclaringType.Resolve(); } catch { }
                    var invoke = del?.Methods.FirstOrDefault(x => x.Name == "Invoke");
                    if (cel == null || invoke == null) continue;
                    if (invoke.Module != mod)
                    {
                        // Delegat z innego modułu (np. Func<ushort,…>) – nie zmienimy go; zgłaszamy, jeśli cel się poszerza.
                        if (cel.Module == mod && !ZgodnyDelegat(cel, invoke)) delegatyObce.Add(new KeyValuePair<MethodDefinition, string>(cel, del.FullName));
                        continue;
                    }
                    if (cel.Parameters.Count == invoke.Parameters.Count) { Polacz(cel, invoke); wRodzinie.Add(cel); wRodzinie.Add(invoke); }
                }
        return wRodzinie.GroupBy(Z).Where(g => g.Count() > 1).Select(g => g.ToList()).ToList();
    }

    // Obcy delegat jest zgodny, jeśli analiza poszerza jego Invoke tak samo jak cel (np. ICities przerabiane razem z grą).
    private bool ZgodnyDelegat(MethodDefinition cel, MethodDefinition invoke)
    {
        if (cel.Parameters.Count != invoke.Parameters.Count) return false;
        for (int k = 0; k < cel.Parameters.Count; k++)
        {
            bool c = Poszerz(AnalizaId.Param(cel, k)) || PoszerzTab(AnalizaId.Param(cel, k));
            bool d = Poszerz(AnalizaId.Param(invoke, k)) || PoszerzTab(AnalizaId.Param(invoke, k));
            if (c && !d) return false;
        }
        return !(Poszerz(AnalizaId.Zwrot(cel)) && !Poszerz(AnalizaId.Zwrot(invoke)));
    }

    private readonly List<KeyValuePair<MethodDefinition, string>> delegatyObce = new List<KeyValuePair<MethodDefinition, string>>();

    // ---------- Array16<T> → Array32<T> ----------
    private TypeDefinition array32;
    private TypeReference array32Ref;
    private readonly Dictionary<string, GenericInstanceType> szersze = new Dictionary<string, GenericInstanceType>();

    // Array32<T> dla Array16<T> (jeden obiekt typu na T – Cecil zapisze go jako jedną specyfikację).
    private GenericInstanceType Na32(TypeReference t16)
    {
        var g = (GenericInstanceType)t16;
        var arg = g.GenericArguments[0];
        if (!szersze.TryGetValue(arg.FullName, out var w))
        {
            w = new GenericInstanceType(array32Ref);
            w.GenericArguments.Add(arg);
            szersze[arg.FullName] = w;
        }
        return w;
    }

    private int ZamienArray16(List<TypeDefinition> typy)
    {
        array32 = typy.FirstOrDefault(t => t.Name == "Array32`1");
        array32Ref = array32;
        if (array32 == null)
        {
            // Obcy moduł (mod): Array32 bierzemy z gry przez odwołanie do Array16<T>.
            var wzor = ZnajdzArray16(typy);
            if (wzor == null) return 0; // mod nie używa Array16<T>
            var array16Def = wzor.ElementType.Resolve();
            array32 = array16Def?.Module.GetType("Array32`1");
            if (array32 == null) { Bledy.Add("Brak Array32`1 w " + array16Def?.Module.Name); return 0; }
            array32Ref = mod.ImportReference(array32);
        }
        int ile = 0;
        foreach (var t in typy)
        {
            foreach (var f in t.Fields) if (a.NaszeArray16(f.FieldType)) { f.FieldType = Na32(f.FieldType); ile++; }
            foreach (var m in t.Methods)
            {
                foreach (var p in m.Parameters) if (a.NaszeArray16(p.ParameterType)) { p.ParameterType = Na32(p.ParameterType); ile++; }
                if (a.NaszeArray16(m.ReturnType)) { m.ReturnType = Na32(m.ReturnType); ile++; }
                if (!m.HasBody) continue;
                foreach (var v in m.Body.Variables) if (a.NaszeArray16(v.VariableType)) { v.VariableType = Na32(v.VariableType); ile++; }
                foreach (var i in m.Body.Instructions)
                {
                    // Odwołanie do pola typu Array16<T> w innym module (np. mod → CitizenManager.m_instances).
                    if (i.Operand is FieldReference ft && !(ft is FieldDefinition) && a.NaszeArray16(ft.FieldType)) { ft.FieldType = Na32(ft.FieldType); ile++; }
                    // Metoda generyczna z tego modułu z parametrem Array16<!!0>, wywołana dla naszego typu (np. Tablice.Powieksz<Building>):
                    // przekierowanie na przeciążenie z Array32<!!0> (musi istnieć w tym samym typie).
                    if (i.Operand is GenericInstanceMethod wg && Rozwiaz(wg) is MethodDefinition wd && wd.Module == mod &&
                        wd.Parameters.Any(p => p.ParameterType is GenericInstanceType pg && pg.ElementType.Name == "Array16`1" &&
                                               a.NaszeArray16(AnalizaId.Inst(p.ParameterType, wg.GenericArguments, null))))
                    {
                        var alt = wd.DeclaringType.Methods.FirstOrDefault(x => x != wd && x.Name == wd.Name && x.Parameters.Count == wd.Parameters.Count &&
                            x.GenericParameters.Count == wd.GenericParameters.Count &&
                            Enumerable.Range(0, x.Parameters.Count).All(k => x.Parameters[k].ParameterType.FullName.Replace("Array32`1", "Array16`1").Replace("System.UInt32", "System.UInt16") ==
                                                                             wd.Parameters[k].ParameterType.FullName.Replace("System.UInt32", "System.UInt16")));
                        if (alt == null) { Bledy.Add("Brak przeciążenia Array32 dla " + AnalizaId.Klucz(wd)); }
                        else
                        {
                            var nowa = new GenericInstanceMethod(alt);
                            foreach (var x in wg.GenericArguments) nowa.GenericArguments.Add(x);
                            i.Operand = nowa;
                            ile++;
                            continue;
                        }
                    }
                    if (i.Operand is MethodReference mt && !(mt is MethodDefinition) && !a.NaszeArray16(mt.DeclaringType))
                    {
                        if (a.NaszeArray16(mt.ReturnType)) { mt.ReturnType = Na32(mt.ReturnType); ile++; }
                        foreach (var p in mt.Parameters) if (a.NaszeArray16(p.ParameterType)) { p.ParameterType = Na32(p.ParameterType); ile++; }
                    }
                    if (i.Operand is FieldReference fr && a.NaszeArray16(fr.DeclaringType))
                    {
                        var def = array32.Fields.First(x => x.Name == fr.Name);
                        i.Operand = new FieldReference(def.Name, Importuj(def.FieldType), Na32(fr.DeclaringType));
                        ile++;
                    }
                    else if (i.Operand is MethodReference mr && a.NaszeArray16(mr.DeclaringType))
                    {
                        var def = array32.Methods.FirstOrDefault(x => x.Name == mr.Name && x.Parameters.Count == mr.Parameters.Count);
                        if (def == null) { Bledy.Add("Brak Array32." + mr.Name); continue; }
                        var nowa = new MethodReference(def.Name, Importuj(def.ReturnType), Na32(mr.DeclaringType))
                        {
                            HasThis = def.HasThis, ExplicitThis = def.ExplicitThis, CallingConvention = def.CallingConvention
                        };
                        foreach (var p in def.Parameters) nowa.Parameters.Add(new ParameterDefinition(Importuj(p.ParameterType)));
                        i.Operand = nowa;
                        ile++;
                    }
                    else if (i.Operand is TypeReference tr && a.NaszeArray16(tr)) { i.Operand = Na32(tr); ile++; }
                }
            }
        }
        return ile;
    }
}
