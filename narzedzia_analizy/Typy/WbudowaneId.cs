using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Pomocnicze typy zapisu numerów wbudowane W SAM Assembly-CSharp (Mono w grze nie rozwiązuje odwołań z gry do zestawu łatki):
//   LBG_ZapisId.PiszId(DataSerializer, uint)   – zawsze 24 bity
//   LBG_ZapisId.CzytajId(DataSerializer): uint – 24 bity, gdy w metadanych jest znacznik „Numery 24 bit”, inaczej 16
//   LBG_TablicaId – zamiennik EncodedArray.UShort (BeginWrite/BeginRead/Write/Read/EndWrite/EndRead)
public sealed class WbudowaneId
{
    public const string Znacznik = "User/Limity Bez Granic/Numery 24 bit";
    public MethodReference Pisz, Czytaj;
    public TypeDefinition Tablica;

    public static WbudowaneId Utworz(ModuleDefinition mod)
    {
        var w = new WbudowaneId();
        // DataSerializer i EncodedArray z ColossalManaged (przez istniejące odwołanie gry).
        var dsRef = AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
            .Select(i => i.Operand as MethodReference).First(r => r != null && r.DeclaringType.FullName == "ColossalFramework.IO.DataSerializer").DeclaringType;
        var ds = dsRef.Resolve();
        var colossal = ds.Module;
        var ea = colossal.GetType("ColossalFramework.IO.EncodedArray");
        var eaU16 = ea.NestedTypes.First(t => t.Name == "UShort");
        var eaU32 = ea.NestedTypes.First(t => t.Name == "UInt");
        MethodReference M(TypeDefinition t, string nazwa, int n = -1) =>
            mod.ImportReference(t.Methods.First(x => x.Name == nazwa && (n < 0 || x.Parameters.Count == n)));
        var dsT = mod.ImportReference(ds);
        var u16T = mod.ImportReference(eaU16);
        var u32T = mod.ImportReference(eaU32);
        var ts = mod.TypeSystem;

        // ---- LBG_ZapisId ----
        var z = new TypeDefinition("", "LBG_ZapisId", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, ts.Object);
        mod.Types.Add(z);
        var ostatni = new FieldDefinition("ostatni", FieldAttributes.Private | FieldAttributes.Static, dsT);
        var rozsz = new FieldDefinition("rozszerzony", FieldAttributes.Private | FieldAttributes.Static, ts.Boolean);
        z.Fields.Add(ostatni); z.Fields.Add(rozsz);

        // static bool Rozszerzony(DataSerializer s)
        var sm = mod.GetType("SimulationManager");
        var metaPole = sm.Fields.First(f => f.Name == "m_metaData");
        var md = mod.GetType("SimulationMetaData");
        var overPole = md.Fields.First(f => f.Name == "m_modOverride");
        var dictT = (GenericInstanceType)overPole.FieldType;
        // Odwołania już obecne w kodzie gry: Dictionary<string,bool>.TryGetValue i Singleton<SimulationManager>.instance.
        var wszystkie = AnalizaId.Wszystkie(mod.Types).SelectMany(x => x.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
            .Select(i => i.Operand as MethodReference).Where(r => r != null).ToList();
        var tryGet = wszystkie.FirstOrDefault(r => r.Name == "TryGetValue" && r.DeclaringType.FullName == dictT.FullName)
                     ?? throw new InvalidOperationException("Brak Dictionary<string,bool>.TryGetValue w grze");
        var getInst = wszystkie.First(r => r.Name == "get_instance" && r.DeclaringType.FullName == "ColossalFramework.Singleton`1<SimulationManager>");

        var roz = new MethodDefinition("Rozszerzony", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Boolean);
        roz.Parameters.Add(new ParameterDefinition("s", ParameterAttributes.None, dsT));
        roz.Body.InitLocals = true;
        var vMd = new VariableDefinition(md); var vD = new VariableDefinition(dictT); var vB = new VariableDefinition(ts.Boolean);
        roz.Body.Variables.Add(vMd); roz.Body.Variables.Add(vD); roz.Body.Variables.Add(vB);
        {
            var il = roz.Body.GetILProcessor();
            var koniec = il.Create(OpCodes.Ldsfld, rozsz);
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldsfld, ostatni)); il.Append(il.Create(OpCodes.Beq, koniec));
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Stsfld, ostatni));
            il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stsfld, rozsz));
            il.Append(il.Create(OpCodes.Call, getInst)); il.Append(il.Create(OpCodes.Ldfld, metaPole)); il.Append(il.Create(OpCodes.Stloc, vMd));
            il.Append(il.Create(OpCodes.Ldloc, vMd)); il.Append(il.Create(OpCodes.Brfalse, koniec));
            il.Append(il.Create(OpCodes.Ldloc, vMd)); il.Append(il.Create(OpCodes.Ldfld, overPole)); il.Append(il.Create(OpCodes.Stloc, vD));
            il.Append(il.Create(OpCodes.Ldloc, vD)); il.Append(il.Create(OpCodes.Brfalse, koniec));
            il.Append(il.Create(OpCodes.Ldloc, vD)); il.Append(il.Create(OpCodes.Ldstr, Znacznik)); il.Append(il.Create(OpCodes.Ldloca, vB));
            il.Append(il.Create(OpCodes.Callvirt, tryGet)); il.Append(il.Create(OpCodes.Brfalse, koniec));
            il.Append(il.Create(OpCodes.Ldloc, vB)); il.Append(il.Create(OpCodes.Stsfld, rozsz));
            il.Append(koniec); il.Append(il.Create(OpCodes.Ret));
        }
        z.Methods.Add(roz);

        var pisz = new MethodDefinition("PiszId", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Void);
        pisz.Parameters.Add(new ParameterDefinition("s", ParameterAttributes.None, dsT));
        pisz.Parameters.Add(new ParameterDefinition("v", ParameterAttributes.None, ts.UInt32));
        { var il = pisz.Body.GetILProcessor(); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Callvirt, M(ds, "WriteUInt24"))); il.Append(il.Create(OpCodes.Ret)); }
        z.Methods.Add(pisz);

        var czytaj = new MethodDefinition("CzytajId", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.UInt32);
        czytaj.Parameters.Add(new ParameterDefinition("s", ParameterAttributes.None, dsT));
        {
            var il = czytaj.Body.GetILProcessor();
            var stary = il.Create(OpCodes.Ldarg_0);
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Call, roz)); il.Append(il.Create(OpCodes.Brfalse, stary));
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Callvirt, M(ds, "ReadUInt24"))); il.Append(il.Create(OpCodes.Ret));
            il.Append(stary); il.Append(il.Create(OpCodes.Callvirt, M(ds, "ReadUInt16"))); il.Append(il.Create(OpCodes.Ret));
        }
        z.Methods.Add(czytaj);

        // ---- LBG_TablicaId ----
        var t = new TypeDefinition("", "LBG_TablicaId", TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, ts.Object);
        mod.Types.Add(t);
        var f16 = new FieldDefinition("u16", FieldAttributes.Private, u16T);
        var f32 = new FieldDefinition("u32", FieldAttributes.Private, u32T);
        t.Fields.Add(f16); t.Fields.Add(f32);
        var ctor = new MethodDefinition(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, ts.Void);
        { var il = ctor.Body.GetILProcessor(); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Call, mod.ImportReference(typeof(object).GetConstructor(Type.EmptyTypes)))); il.Append(il.Create(OpCodes.Ret)); }
        t.Methods.Add(ctor);

        MethodDefinition Stat(string nazwa) { var m = new MethodDefinition(nazwa, MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, t); m.Parameters.Add(new ParameterDefinition("s", ParameterAttributes.None, dsT)); t.Methods.Add(m); return m; }
        MethodDefinition Inst(string nazwa, TypeReference zwrot) { var m = new MethodDefinition(nazwa, MethodAttributes.Public | MethodAttributes.HideBySig, zwrot); t.Methods.Add(m); return m; }

        var bw = Stat("BeginWrite");
        { var il = bw.Body.GetILProcessor(); il.Append(il.Create(OpCodes.Newobj, ctor)); il.Append(il.Create(OpCodes.Dup)); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Call, M(eaU32, "BeginWrite"))); il.Append(il.Create(OpCodes.Stfld, f32)); il.Append(il.Create(OpCodes.Ret)); }
        var br = Stat("BeginRead");
        {
            var il = br.Body.GetILProcessor();
            var stary = il.Create(OpCodes.Ldarg_0);
            il.Append(il.Create(OpCodes.Newobj, ctor)); il.Append(il.Create(OpCodes.Dup));
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Call, roz)); il.Append(il.Create(OpCodes.Brfalse, stary));
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Call, M(eaU32, "BeginRead"))); il.Append(il.Create(OpCodes.Stfld, f32)); il.Append(il.Create(OpCodes.Ret));
            il.Append(stary); il.Append(il.Create(OpCodes.Call, M(eaU16, "BeginRead"))); il.Append(il.Create(OpCodes.Stfld, f16)); il.Append(il.Create(OpCodes.Ret));
        }
        var wr = Inst("Write", ts.Void); wr.Parameters.Add(new ParameterDefinition("v", ParameterAttributes.None, ts.UInt32));
        { var il = wr.Body.GetILProcessor(); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, f32)); il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Callvirt, M(eaU32, "Write"))); il.Append(il.Create(OpCodes.Ret)); }
        var ew = Inst("EndWrite", ts.Void);
        { var il = ew.Body.GetILProcessor(); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, f32)); il.Append(il.Create(OpCodes.Callvirt, M(eaU32, "EndWrite"))); il.Append(il.Create(OpCodes.Ret)); }
        void Dwa(MethodDefinition m, string nazwa)
        {
            var il = m.Body.GetILProcessor();
            var stary = il.Create(OpCodes.Ldarg_0);
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, f32)); il.Append(il.Create(OpCodes.Brfalse, stary));
            il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, f32)); il.Append(il.Create(OpCodes.Callvirt, M(eaU32, nazwa))); il.Append(il.Create(OpCodes.Ret));
            il.Append(stary); il.Append(il.Create(OpCodes.Ldfld, f16)); il.Append(il.Create(OpCodes.Callvirt, M(eaU16, nazwa))); il.Append(il.Create(OpCodes.Ret));
        }
        Dwa(Inst("Read", ts.UInt32), "Read");
        Dwa(Inst("EndRead", ts.Void), "EndRead");

        w.Pisz = pisz; w.Czytaj = czytaj; w.Tablica = t;
        return w;
    }
}
