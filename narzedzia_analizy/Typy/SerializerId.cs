using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Przeróbka zapisu/odczytu numerów obiektów w serializerze gry:
//   DataSerializer.WriteUInt16(numer) → ZapisId.PiszId(s, numer)   (24 bity)
//   DataSerializer.ReadUInt16() → numer  → ZapisId.CzytajId(s)      (16 lub 24 bity wg znacznika zapisu)
//   EncodedArray.UShort z numerami        → TablicaId               (cała zmienna i wszystkie wywołania na niej)
// Typy pomocnicze (ZapisId, TablicaId) są w łatce – podawane z zewnątrz jako System.Type.
public static class SerializerId
{
    public static int Przerob(ModuleDefinition mod, AnalizaId a, WbudowaneId wb, List<string> raport, List<string> bledy)
    {
        var moje = new HashSet<Instruction>(AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions));
        var pisz = wb.Pisz;
        var czytaj = wb.Czytaj;
        TypeReference tabTyp = wb.Tablica;
        int ile = 0, tablic = 0;

        bool NumerWZapisie(Instruction i) => a.Zapisy.TryGetValue(i, out var s) && s.Any(a.DoPoszerzenia);
        bool NumerWOdczycie(Instruction i) => a.Odczyty.Contains(i) && a.Konsumenci.TryGetValue(i, out var k) && k.Any(x => x == AnalizaId.Korzen || a.DoPoszerzenia(x));
        void UsunRzutowania(Instruction zapis)
        {
            if (!a.ZrodlaZapisow.TryGetValue(zapis, out var zr)) return;
            foreach (var c in zr)
                if (c.OpCode.Code == Code.Conv_U2 || c.OpCode.Code == Code.Conv_I2 || c.OpCode.Code == Code.Conv_Ovf_U2 || c.OpCode.Code == Code.Conv_Ovf_U2_Un)
                { c.OpCode = OpCodes.Nop; c.Operand = null; }
        }

        foreach (var m in AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(x => x.HasBody))
        {
            var ins = m.Body.Instructions;
            // 1) DataSerializer.Write/ReadUInt16
            foreach (var i in ins)
            {
                if (!moje.Contains(i) || !(i.Operand is MethodReference mr) || mr.DeclaringType.FullName != "ColossalFramework.IO.DataSerializer") continue;
                if (mr.Name == "WriteUInt16" && NumerWZapisie(i)) { UsunRzutowania(i); i.OpCode = OpCodes.Call; i.Operand = pisz; ile++; }
                else if (mr.Name == "ReadUInt16" && NumerWOdczycie(i)) { i.OpCode = OpCodes.Call; i.Operand = czytaj; ile++; }
            }
            // 2) EncodedArray.UShort: zmienne, na których zapisywany/odczytywany jest numer.
            var zmienne = new HashSet<VariableDefinition>();
            foreach (var i in ins)
            {
                if (!(i.Operand is MethodReference mr) || mr.DeclaringType.FullName != "ColossalFramework.IO.EncodedArray/UShort") continue;
                bool numer = (mr.Name == "Write" && NumerWZapisie(i)) || (mr.Name == "Read" && NumerWOdczycie(i));
                if (!numer) continue;
                var v = Obiekt(m, i);
                if (v != null) zmienne.Add(v);
                else bledy.Add("Serializer: nie rozpoznano tablicy EncodedArray.UShort w " + AnalizaId.Klucz(m) + " @IL_" + i.Offset.ToString("X4"));
            }
            if (zmienne.Count == 0) continue;
            // Najpierw przypisanie wywołanie → zmienna (przed zmianą typów), potem zmiany.
            var doZmiany = new List<KeyValuePair<Instruction, string>>();
            foreach (var i in ins)
            {
                if (!(i.Operand is MethodReference mr) || mr.DeclaringType.FullName != "ColossalFramework.IO.EncodedArray/UShort") continue;
                var v = (mr.Name == "BeginWrite" || mr.Name == "BeginRead") ? Zmienna(m, i.Next) : Obiekt(m, i);
                if (v != null && zmienne.Contains(v)) doZmiany.Add(new KeyValuePair<Instruction, string>(i, mr.Name));
            }
            foreach (var kv in doZmiany)
            {
                if (kv.Value == "Write") UsunRzutowania(kv.Key);
                kv.Key.Operand = wb.Tablica.Methods.First(x => x.Name == kv.Value);
            }
            foreach (var v in zmienne) { v.VariableType = tabTyp; tablic++; }
        }
        if (ile + tablic > 0) raport.Add("Serializer: wywołań " + ile + ", tablic EncodedArray→TablicaId " + tablic);
        return ile + tablic;
    }

    private static VariableDefinition Zmienna(MethodDefinition m, Instruction i)
    {
        if (i == null) return null;
        switch (i.OpCode.Code)
        {
            case Code.Stloc: case Code.Stloc_S: case Code.Stloc_0: case Code.Stloc_1: case Code.Stloc_2: case Code.Stloc_3:
            case Code.Ldloc: case Code.Ldloc_S: case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3:
                return AnalizaId.ZmiennaInstrukcji(m, i);
        }
        return null;
    }

    // Zmienna z obiektem EncodedArray.UShort, na którym wołana jest metoda: najbliższe wcześniejsze ldloc tego typu.
    private static VariableDefinition Obiekt(MethodDefinition m, Instruction wywolanie)
    {
        for (var p = wywolanie.Previous; p != null && wywolanie.Offset - p.Offset < 200; p = p.Previous)
        {
            var v = Zmienna(m, p);
            if (v != null && p.OpCode.Code.ToString().StartsWith("Ldloc") && v.VariableType.FullName == "ColossalFramework.IO.EncodedArray/UShort") return v;
        }
        return null;
    }
}
