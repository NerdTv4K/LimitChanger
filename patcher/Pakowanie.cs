using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace LimityBezGranic.Patch
{
    // Miejsca, w których gra pakuje numer obiektu w 16 bitów innej liczby – po poszerzeniu numerów (do 262 144)
    // trzeba je przenieść do osobnego pola.
    // Trolejbus: TrolleybusAI.CachePathData trzyma numer następnego odcinka w górnych 16 bitach Vehicle.m_flags2,
    // a FindWireConnection / GetDebugString czytają go przez (m_flags2 & 0xFFFF0000) >> 16.
    // Nowe pole Vehicle.m_lbgNextSegment (nie jest zapisywane – po wczytaniu trolejbus odtworzy je przy następnym kroku ścieżki).
    internal static class Pakowanie
    {
        internal static void Przerob(ModuleDefinition mod, List<string> raport, List<string> bledy)
        {
            var vehicle = mod.GetType("Vehicle");
            var flags2 = vehicle?.Fields.FirstOrDefault(f => f.Name == "m_flags2");
            if (flags2 == null) { bledy.Add("Pakowanie: brak Vehicle.m_flags2"); return; }
            var pole = new FieldDefinition("m_lbgNextSegment", FieldAttributes.Public, mod.TypeSystem.UInt32);
            vehicle.Fields.Add(pole);
            int zapisy = 0, odczyty = 0;
            foreach (var t in mod.Types.Where(x => x.Name == "TrolleybusAI"))
                foreach (var m in t.Methods.Where(x => x.HasBody))
                {
                    var il = m.Body.GetILProcessor();
                    var ins = m.Body.Instructions;
                    for (int i = 0; i < ins.Count; i++)
                    {
                        // Zapis: ldarg nextSegment; ldc.i4.s 16; shl; or; stfld m_flags2 → dodatkowo vehicleData.m_lbgNextSegment = nextSegment.
                        if (m.Name == "CachePathData" && i >= 4 && ins[i].OpCode.Code == Code.Stfld && ((FieldReference)ins[i].Operand).Name == "m_flags2" &&
                            ins[i - 1].OpCode.Code == Code.Or && ins[i - 2].OpCode.Code == Code.Shl && Stala(ins[i - 3]) == 16 &&
                            ins[i - 4].Operand is ParameterDefinition seg && seg.Name == "nextSegment")
                        {
                            var vd = m.Parameters.First(p => p.Name == "vehicleData");
                            var a = il.Create(OpCodes.Ldarg, vd);
                            var b = il.Create(OpCodes.Ldarg, seg);
                            var c = il.Create(OpCodes.Stfld, pole);
                            il.InsertAfter(ins[i], a); il.InsertAfter(a, b); il.InsertAfter(b, c);
                            zapisy++;
                        }
                        // Odczyt: ldfld m_flags2; ldc 0xFFFF0000; and; ldc.i4.s 16; shr → ldfld m_lbgNextSegment.
                        if (ins[i].OpCode.Code == Code.Ldfld && ((FieldReference)ins[i].Operand).Name == "m_flags2" && i + 4 < ins.Count &&
                            Stala(ins[i + 1]) == unchecked((int)0xFFFF0000) && ins[i + 2].OpCode.Code == Code.And && Stala(ins[i + 3]) == 16 &&
                            (ins[i + 4].OpCode.Code == Code.Shr || ins[i + 4].OpCode.Code == Code.Shr_Un))
                        {
                            ins[i].Operand = pole;
                            for (int k = 1; k <= 4; k++) { ins[i + k].OpCode = OpCodes.Nop; ins[i + k].Operand = null; }
                            if (i + 5 < ins.Count && ins[i + 5].OpCode.Code == Code.Conv_U2) { ins[i + 5].OpCode = OpCodes.Nop; ins[i + 5].Operand = null; }
                            odczyty++;
                        }
                    }
                }
            if (zapisy == 0 || odczyty == 0) bledy.Add("Pakowanie trolejbusu: zapisów " + zapisy + ", odczytów " + odczyty + " (oczekiwano 1 i 2)");
            else raport.Add("Trolejbus: następny odcinek w Vehicle.m_lbgNextSegment (zapisy " + zapisy + ", odczyty " + odczyty + ")");
        }

        private static int? Stala(Instruction i)
        {
            switch (i.OpCode.Code)
            {
                case Code.Ldc_I4: return (int)i.Operand;
                case Code.Ldc_I4_S: return (sbyte)i.Operand;
                case Code.Ldc_I4_8: return 8;
                default: return null;
            }
        }
    }
}
