using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Mody szukają metod gry przez refleksję z listą typów parametrów:
//   typeof(X).GetMethod("Nazwa", …, new Type[] { typeof(ushort), … })
//   AccessTools.Method(typeof(X), "Nazwa", new[] { typeof(ushort), … })
//   [HarmonyPatch(typeof(X), "Nazwa", new[] { typeof(ushort), … })]
// Po poszerzeniu parametru w grze takie wyszukiwanie nie trafia – zamieniamy typeof(ushort) na typeof(uint)
// tam, gdzie wskazana metoda gry ma w tym miejscu poszerzony parametr.
public static class Refleksja
{
    public static int Popraw(ModuleDefinition mod, AnalizaId a, List<string> raport)
    {
        int ile = 0;
        var u32 = mod.TypeSystem.UInt32;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
        {
            foreach (var m in t.Methods.Where(x => x.HasBody)) ile += PoprawKod(m, a, u32, raport);
            // Typ i nazwa celu mogą być w innym atrybucie niż lista typów (także na klasie, a lista na metodzie).
            Domyslne(t.CustomAttributes, null, null, out var tTyp, out var tNazwa);
            foreach (var m in t.Methods) ile += PoprawAtrybuty(m.CustomAttributes, a, u32, raport, tTyp, tNazwa);
            ile += PoprawAtrybuty(t.CustomAttributes, a, u32, raport, tTyp, tNazwa);
        }
        return ile;
    }

    // Metoda gry o nazwie i liczbie parametrów (szukamy też w klasach bazowych – GetMethod widzi metody odziedziczone).
    private static MethodDefinition Znajdz(TypeReference typ, string nazwa, int liczba)
    {
        TypeDefinition d;
        try { d = typ.Resolve(); } catch { return null; }
        while (d != null)
        {
            var m = d.Methods.FirstOrDefault(x => x.Name == nazwa && x.Parameters.Count == liczba);
            if (m != null) return m;
            try { d = d.BaseType?.Resolve(); } catch { return null; }
        }
        return null;
    }

    private static bool Poszerzony(AnalizaId a, MethodDefinition m, int k) =>
        k < m.Parameters.Count && AnalizaId.Ushort(m.Parameters[k].ParameterType) && a.DoPoszerzenia(AnalizaId.Param(m, k));

    // Porównanie typu parametru znalezionej metody z typeof(ushort):
    //   foreach (var m in typeof(NetSegment).GetMethods(…)) if (m.GetParameters()[1].ParameterType != typeof(ushort)) continue;
    // (Light and Shade: NetSegment.RenderInstance „the private 5-argument one” – GitHub #7). W pełnym trybie numer w metodzie
    // gry jest uint, więc mod jej nie znajdował. Po get_ParameterType wstawiamy: uint → traktuj jak ushort
    //   dup; ldtoken uint32; GetTypeFromHandle; ceq; brfalse L; pop; ldtoken uint16; GetTypeFromHandle; L: (dalej jak było)
    // Tylko przy bezpośrednim porównaniu z typeof(ushort) (ceq, beq, bne.un, op_Equality/op_Inequality, Equals).
    private static int PoprawPorownaniaTypow(MethodDefinition m, TypeReference u32, List<string> raport)
    {
        int ile = 0;
        var ins = m.Body.Instructions;
        for (int i = 1; i + 2 < ins.Count; i++)
        {
            var pt = ins[i - 1];
            if (!(pt.OpCode.Code == Code.Callvirt || pt.OpCode.Code == Code.Call) || !(pt.Operand is MethodReference pm) ||
                pm.Name != "get_ParameterType" || pm.DeclaringType.FullName != "System.Reflection.ParameterInfo") continue;
            if (ins[i].OpCode.Code != Code.Ldtoken || !(ins[i].Operand is TypeReference tr) || tr.MetadataType != MetadataType.UInt16) continue;
            if (!(ins[i + 1].Operand is MethodReference gt) || gt.Name != "GetTypeFromHandle") continue;
            var c = ins[i + 2];
            bool porownanie = c.OpCode.Code == Code.Ceq || c.OpCode.Code == Code.Beq || c.OpCode.Code == Code.Beq_S ||
                              c.OpCode.Code == Code.Bne_Un || c.OpCode.Code == Code.Bne_Un_S ||
                              (c.Operand is MethodReference op && (op.Name == "op_Equality" || op.Name == "op_Inequality" || op.Name == "Equals"));
            if (!porownanie) continue;
            if (ile == 0) DlugieSkoki(m);
            var il = m.Body.GetILProcessor();
            var cel = ins[i];
            var nowe = new[]
            {
                il.Create(OpCodes.Dup),
                il.Create(OpCodes.Ldtoken, u32),
                il.Create(OpCodes.Call, gt),
                il.Create(OpCodes.Ceq),
                il.Create(OpCodes.Brfalse, cel),
                il.Create(OpCodes.Pop),
                il.Create(OpCodes.Ldtoken, tr),
                il.Create(OpCodes.Call, gt),
            };
            var po = pt;
            foreach (var x in nowe) { il.InsertAfter(po, x); po = x; }
            i += nowe.Length + 2;
            ile++;
            raport.Add("Refleksja: typ parametru porównywany z typeof(ushort) – uint też pasuje (" + m.DeclaringType.Name + "." + m.Name + ")");
        }
        return ile;
    }

    // Krótkie skoki (±127 bajtów) → długie, zanim wstawimy instrukcje (inaczej przesunięcie mogłoby nie zmieścić się w bajcie).
    private static void DlugieSkoki(MethodDefinition m)
    {
        foreach (var x in m.Body.Instructions)
        {
            switch (x.OpCode.Code)
            {
                case Code.Br_S: x.OpCode = OpCodes.Br; break;
                case Code.Brfalse_S: x.OpCode = OpCodes.Brfalse; break;
                case Code.Brtrue_S: x.OpCode = OpCodes.Brtrue; break;
                case Code.Beq_S: x.OpCode = OpCodes.Beq; break;
                case Code.Bge_S: x.OpCode = OpCodes.Bge; break;
                case Code.Bgt_S: x.OpCode = OpCodes.Bgt; break;
                case Code.Ble_S: x.OpCode = OpCodes.Ble; break;
                case Code.Blt_S: x.OpCode = OpCodes.Blt; break;
                case Code.Bne_Un_S: x.OpCode = OpCodes.Bne_Un; break;
                case Code.Bge_Un_S: x.OpCode = OpCodes.Bge_Un; break;
                case Code.Bgt_Un_S: x.OpCode = OpCodes.Bgt_Un; break;
                case Code.Ble_Un_S: x.OpCode = OpCodes.Ble_Un; break;
                case Code.Blt_Un_S: x.OpCode = OpCodes.Blt_Un; break;
                case Code.Leave_S: x.OpCode = OpCodes.Leave; break;
            }
        }
    }

    private static int PoprawKod(MethodDefinition m, AnalizaId a, TypeReference u32, List<string> raport)
    {
        int ile = PoprawPorownaniaTypow(m, u32, raport);
        var ins = m.Body.Instructions;
        for (int i = 0; i + 2 < ins.Count; i++)
        {
            // ldtoken X; call GetTypeFromHandle; ldstr "Nazwa"
            if (ins[i].OpCode.Code != Code.Ldtoken || !(ins[i].Operand is TypeReference typ)) continue;
            if (!(ins[i + 1].Operand is MethodReference gt) || gt.Name != "GetTypeFromHandle") continue;
            if (ins[i + 2].OpCode.Code != Code.Ldstr) continue;
            string nazwa = (string)ins[i + 2].Operand;
            // Dalej: budowa tablicy typów aż do wywołania szukającego metody.
            var elementy = new Dictionary<int, Instruction>();
            int dlugosc = -1, ostatniIndeks = -1;
            for (int j = i + 3; j < ins.Count && j < i + 600; j++) // długie listy (np. NetTool.CreateNode: 19 typów × ~6 instrukcji)
            {
                var c = ins[j];
                if (c.OpCode.Code == Code.Newarr && c.Operand is TypeReference et && et.FullName == "System.Type")
                    dlugosc = Stala(c.Previous);
                else if (c.OpCode.Code == Code.Ldtoken && c.Operand is TypeReference el && dlugosc >= 0)
                {
                    int k = Stala(c.Previous);
                    if (k >= 0) { ostatniIndeks = k; elementy[k] = c; }
                }
                // Każde wywołanie, które dostaje zbudowaną tablicę typów: GetMethod/AccessTools.Method, ale też własne
                // pomocnicze funkcje modów (np. IMT: AddPostfix(typ łatki, nazwa, typeof(NetManager), "CreateSegment", Type[])).
                // Bezpieczne, bo niżej i tak zmieniamy tylko parametry, które wskazana metoda gry ma poszerzone.
                else if ((c.OpCode.Code == Code.Call || c.OpCode.Code == Code.Callvirt || c.OpCode.Code == Code.Newobj) && c.Operand is MethodReference wyw &&
                         wyw.Parameters.Any(p => p.ParameterType.FullName == "System.Type[]") && dlugosc >= 0)
                {
                    if (dlugosc <= 0) break;
                    var cel = Znajdz(typ, nazwa, dlugosc);
                    if (cel == null) break;
                    foreach (var kv in elementy)
                        if (((TypeReference)kv.Value.Operand).MetadataType == MetadataType.UInt16 && Poszerzony(a, cel, kv.Key))
                        {
                            kv.Value.Operand = u32;
                            ile++;
                            raport.Add("Refleksja: " + typ.Name + "." + nazwa + " param " + kv.Key + " ushort → uint (" + m.DeclaringType.Name + "." + m.Name + ")");
                        }
                    break;
                }
                else if (c.OpCode.Code == Code.Ldstr && dlugosc < 0) break; // inna nazwa – nowe wyszukiwanie
            }
        }
        return ile;
    }

    // Stała ldc.i4 przed instrukcją (indeks/rozmiar tablicy).
    private static int Stala(Instruction i)
    {
        if (i == null) return -1;
        switch (i.OpCode.Code)
        {
            case Code.Ldc_I4_0: return 0; case Code.Ldc_I4_1: return 1; case Code.Ldc_I4_2: return 2; case Code.Ldc_I4_3: return 3;
            case Code.Ldc_I4_4: return 4; case Code.Ldc_I4_5: return 5; case Code.Ldc_I4_6: return 6; case Code.Ldc_I4_7: return 7;
            case Code.Ldc_I4_8: return 8;
            case Code.Ldc_I4_S: return (sbyte)i.Operand;
            case Code.Ldc_I4: return (int)i.Operand;
            case Code.Dup: return Stala(i.Previous); // dup; ldc.i4 k – indeks jest po dup
        }
        return -1;
    }

    // [HarmonyPatch(typeof(X), "Nazwa", new Type[] { … })] i podobne atrybuty.
    private static void Domyslne(IEnumerable<CustomAttribute> atrybuty, TypeReference domTyp, string domNazwa, out TypeReference typ, out string nazwa)
    {
        typ = domTyp; nazwa = domNazwa;
        foreach (var at in atrybuty.Where(x => x.AttributeType.Name.StartsWith("Harmony") && x.HasConstructorArguments))
            foreach (var arg in at.ConstructorArguments)
            {
                if (arg.Value is TypeReference tr && (typ == domTyp)) typ = tr;
                if (arg.Value is string s && (nazwa == domNazwa)) nazwa = s;
            }
    }

    private static bool ZgodnyTyp(TypeReference parametr, TypeReference zTablicy)
    {
        if (parametr is ByReferenceType br) parametr = br.ElementType;
        if (zTablicy is ByReferenceType bz) zTablicy = bz.ElementType;
        string Norm(string x) => x.Replace("System.UInt32", "System.UInt16").Replace("/", "+");
        return Norm(parametr.FullName) == Norm(zTablicy.FullName) || parametr.Name == zTablicy.Name;
    }

    // Przeciążenie o zgodnych typach parametrów (ushort ≈ uint), szukane też w klasach bazowych.
    private static MethodDefinition ZnajdzTypy(TypeReference typ, string nazwa, CustomAttributeArgument[] tablica)
    {
        TypeDefinition d;
        try { d = typ.Resolve(); } catch { return null; }
        while (d != null)
        {
            var m = d.Methods.FirstOrDefault(x => x.Name == nazwa && x.Parameters.Count == tablica.Length &&
                Enumerable.Range(0, tablica.Length).All(k => ZgodnyTyp(x.Parameters[k].ParameterType, (TypeReference)tablica[k].Value)));
            if (m != null) return m;
            try { d = d.BaseType?.Resolve(); } catch { return null; }
        }
        return Znajdz(typ, nazwa, tablica.Length);
    }

    private static int PoprawAtrybuty(IEnumerable<CustomAttribute> atrybuty, AnalizaId a, TypeReference u32, List<string> raport, TypeReference domTyp = null, string domNazwa = null)
    {
        int ile = 0;
        Domyslne(atrybuty, domTyp, domNazwa, out var wspTyp, out var wspNazwa);
        foreach (var at in atrybuty)
        {
            if (!at.AttributeType.Name.StartsWith("Harmony") || !at.HasConstructorArguments) continue;
            var args = at.ConstructorArguments;
            var typ = args.FirstOrDefault(x => x.Value is TypeReference).Value as TypeReference ?? wspTyp;
            var nazwa = args.FirstOrDefault(x => x.Value is string).Value as string ?? wspNazwa;
            int iTab = -1;
            for (int k = 0; k < args.Count; k++)
                if (args[k].Value is CustomAttributeArgument[] tab && tab.All(e => e.Value is TypeReference)) iTab = k;
            if (typ == null || nazwa == null || iTab < 0) continue;
            var tablica = (CustomAttributeArgument[])args[iTab].Value;
            var cel = ZnajdzTypy(typ, nazwa, tablica);
            if (cel == null) continue;
            for (int k = 0; k < tablica.Length; k++)
                if (((TypeReference)tablica[k].Value).MetadataType == MetadataType.UInt16 && Poszerzony(a, cel, k))
                {
                    tablica[k] = new CustomAttributeArgument(tablica[k].Type, u32);
                    ile++;
                    raport.Add("Refleksja (atrybut): " + typ.Name + "." + nazwa + " param " + k + " ushort → uint");
                }
        }
        return ile;
    }
}
