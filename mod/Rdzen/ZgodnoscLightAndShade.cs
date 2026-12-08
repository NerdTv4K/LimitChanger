using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace LimityBezGranic
{
    // Light and Shade (ant8163): VehicleLights.Begin trzyma stan świateł aut (hamowanie, długie, kiedy widziane)
    // w tablicach new float[65536] / new bool[65536], indeksowanych numerem pojazdu. W pełnym trybie numery
    // pojazdów sięgają 262 144 – auto z numerem ≥ 65 536 rzuca IndexOutOfRange w łatce na Vehicle.RenderInstance,
    // gra przerywa rysowanie tego auta i auta migają.
    // Poprawka w pamięci: rozmiar tych tablic = rozmiar tablicy pojazdów w grze (nie mniej niż 65 536).
    internal static class ZgodnoscLightAndShade
    {
        private static int ile;
        private static bool zalozona;

        internal static void Zastosuj()
        {
            var ls = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "LightAndShade");
            if (ls == null) return;
            var metoda = ls.GetType("RealLight.Lighting.VehicleLights")?.GetMethod("Begin", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (metoda == null) { Log.Info("Light and Shade: brak VehicleLights.Begin – nic do poprawy."); return; }
            if (zalozona) return;
            zalozona = true;
            ile = 0;
            Latki.Harmony.Patch(metoda, transpiler: new HarmonyMethod(typeof(ZgodnoscLightAndShade), nameof(Popraw)));
            Log.Info("Light and Shade: tablice świateł aut 65536 → rozmiar tablicy pojazdów (podmienione: " + ile + ").");
        }

        public static int Rozmiar()
        {
            int n = VehicleManager.exists ? VehicleManager.instance.m_vehicles.m_buffer.Length : 0;
            return Math.Max(65536, n);
        }

        private static IEnumerable<CodeInstruction> Popraw(IEnumerable<CodeInstruction> kod)
        {
            var lista = kod.ToList();
            var rozmiar = AccessTools.Method(typeof(ZgodnoscLightAndShade), nameof(Rozmiar));
            for (int i = 0; i < lista.Count - 1; i++)
            {
                var c = lista[i];
                if ((c.opcode == OpCodes.Ldc_I4 || c.opcode == OpCodes.Ldc_I4_S) && c.operand != null
                    && Convert.ToInt32(c.operand) == 65536 && lista[i + 1].opcode == OpCodes.Newarr)
                {
                    c.opcode = OpCodes.Call;
                    c.operand = rozmiar;
                    ile++;
                }
            }
            return lista;
        }
    }
}
