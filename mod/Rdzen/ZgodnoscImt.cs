using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace LimityBezGranic
{
    // Intersection Marking Tool 1.15: jego transpiler LoadingManager.LoadCustomContent ma na sztywno numery zmiennych
    // z gry 1.21.1 (GameObject 47, NetInfo 54, bool 55). W 1.21.2 numery się przesunęły – łatka IMT daje błędny kod,
    // Harmony jej nie zakłada, a IMT pokazuje „Wystąpiły błędy podczas ładowania moda”.
    // W pełnym trybie poprawia to przeróbka pliku IMT (patcher). W trybie podstawowym plików nie ruszamy, więc
    // poprawiamy w pamięci: transpiler na transpilerze IMT podmienia te trzy liczby na numery z bieżącej gry.
    // Musi zadziałać, zanim IMT założy swoje łatki (Limit Changer startuje wcześniej).
    internal static class ZgodnoscImt
    {
        private static Dictionary<int, int> mapa;
        private static int ile;

        internal static void Zastosuj()
        {
            if (Gra.Przerobiona) return; // plik IMT poprawiony już przez przeróbkę
            var imt = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "IntersectionMarkingTool");
            if (imt == null) return;
            var metoda = imt.GetType("IMT.Mod")?.GetMethod("LoadingManagerLoadCustomContentTranspiler", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (metoda == null) { Log.Info("IMT: brak transpilera LoadCustomContent – nic do poprawy."); return; }

            var it = typeof(LoadingManager).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public).FirstOrDefault(t => t.Name.StartsWith("<LoadCustomContent>"));
            var zm = it?.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetMethodBody()?.LocalVariables;
            if (zm == null) { Log.Blad("IMT: nie odczytano zmiennych LoadCustomContent."); return; }
            var net = zm.FirstOrDefault(v => v.LocalType == typeof(NetInfo));
            if (net == null) return;
            var go = zm.LastOrDefault(v => v.LocalType == typeof(UnityEngine.GameObject) && v.LocalIndex < net.LocalIndex);
            var fl = zm.FirstOrDefault(v => v.LocalType == typeof(bool) && v.LocalIndex > net.LocalIndex);
            if (go == null || fl == null) return;
            if (go.LocalIndex == 47 && net.LocalIndex == 54 && fl.LocalIndex == 55) return; // gra ma stare numery – IMT działa
            mapa = new Dictionary<int, int> { { 47, go.LocalIndex }, { 54, net.LocalIndex }, { 55, fl.LocalIndex } };

            Latki.Harmony.Patch(metoda, transpiler: new HarmonyMethod(typeof(ZgodnoscImt), nameof(Popraw)));
            Log.Info("IMT: numery zmiennych LoadCustomContent 47/54/55 → " + go.LocalIndex + "/" + net.LocalIndex + "/" + fl.LocalIndex + " (podmienione stałe: " + ile + ").");
        }

        private static IEnumerable<CodeInstruction> Popraw(IEnumerable<CodeInstruction> kod)
        {
            foreach (var c in kod)
            {
                if ((c.opcode == OpCodes.Ldc_I4_S || c.opcode == OpCodes.Ldc_I4) && c.operand != null
                    && mapa.TryGetValue(Convert.ToInt32(c.operand), out int nowy))
                {
                    c.opcode = OpCodes.Ldc_I4;
                    c.operand = nowy;
                    ile++;
                }
                yield return c;
            }
        }
    }
}
