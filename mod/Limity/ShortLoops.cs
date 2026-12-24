using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace LimityBezGranic
{
    // GitHub #15 (22.12.2026): placing the Airline HQ froze the simulation. VehicleManager.AirlineModified counts with a ushort
    // up to the array length. With 65 536 vehicles the counter goes 65 535 -> 0 and the loop never ends. The game has the same
    // loop in EventManager.InvalidatePathsOnClosedRoads (events that close roads). The asset editor's loops over nodes and
    // segments are handled in Siatka.ZalozOgraniczenieLicznikow.
    // Without full mode only: there the game's object numbers, and so these counters, are already 32-bit.
    internal static class ShortLoops
    {
        // Every ushort loop of the game over the vehicle array (the tests look for any other one).
        internal static IEnumerable<MethodBase> Vehicles()
        {
            yield return AccessTools.Method(typeof(VehicleManager), "AirlineModified");
            yield return AccessTools.Method(typeof(EventManager), "InvalidatePathsOnClosedRoads");
        }

        internal static void Apply(IEnumerable<MethodBase> methods)
        {
            if (Gra.Przerobiona || Latki.TrybTestu) return;
            foreach (var m in methods)
            {
                try { Latki.Harmony.Patch(m, transpiler: new HarmonyMethod(typeof(ShortLoops), nameof(Transpiler))); }
                catch (Exception e) { Log.Blad("16-bit loop in " + (m == null ? "?" : m.DeclaringType.Name + "." + m.Name) + " not fixed: " + e.Message); }
            }
        }

        // Locals of type ushort that are counted up: ldloc x; ldc.i4.1; add; conv.u2; stloc x.
        internal static HashSet<int> Counters(IList<CodeInstruction> code)
        {
            var found = new HashSet<int>();
            for (int i = 4; i < code.Count; i++)
                if (code[i - 1].opcode == OpCodes.Conv_U2 && code[i - 2].opcode == OpCodes.Add && code[i - 3].opcode == OpCodes.Ldc_I4_1
                    && Local(code[i], true) is int s && Local(code[i - 4], false) == s) found.Add(s);
            return found;
        }

        // The counter moves to an int local. Where the game passes it on as a ushort, the value is always below 65 536.
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator il)
        {
            var code = new List<CodeInstruction>(instructions);
            var counters = Counters(code);
            var wide = new Dictionary<int, LocalBuilder>();
            foreach (int c in counters) wide[c] = il.DeclareLocal(typeof(int));
            for (int i = 0; i < code.Count; i++)
            {
                if (Local(code[i], true) is int s && wide.ContainsKey(s))
                {
                    if (i > 1 && code[i - 1].opcode == OpCodes.Conv_U2 && code[i - 2].opcode == OpCodes.Add) { code[i - 1].opcode = OpCodes.Nop; code[i - 1].operand = null; }
                    code[i].opcode = OpCodes.Stloc; code[i].operand = wide[s];
                }
                else if (Local(code[i], false) is int l && wide.ContainsKey(l)) { code[i].opcode = OpCodes.Ldloc; code[i].operand = wide[l]; }
                else if ((code[i].opcode == OpCodes.Ldloca || code[i].opcode == OpCodes.Ldloca_S) && Index(code[i].operand) is int a && wide.ContainsKey(a))
                    throw new InvalidOperationException("the counter is passed by reference");
            }
            return code;
        }

        private static int? Index(object operand) => operand is LocalVariableInfo v ? v.LocalIndex : operand == null ? (int?)null : Convert.ToInt32(operand);

        private static int? Local(CodeInstruction c, bool store)
        {
            var o = c.opcode;
            if (store)
                return o == OpCodes.Stloc_0 ? 0 : o == OpCodes.Stloc_1 ? 1 : o == OpCodes.Stloc_2 ? 2 : o == OpCodes.Stloc_3 ? 3 : o == OpCodes.Stloc || o == OpCodes.Stloc_S ? Index(c.operand) : null;
            return o == OpCodes.Ldloc_0 ? 0 : o == OpCodes.Ldloc_1 ? 1 : o == OpCodes.Ldloc_2 ? 2 : o == OpCodes.Ldloc_3 ? 3 : o == OpCodes.Ldloc || o == OpCodes.Ldloc_S ? Index(c.operand) : null;
        }
    }
}
