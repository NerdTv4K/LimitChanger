using System;
using System.Reflection;
using System.Threading;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // 15.12 (GitHub #10): FreeFill (GroundClear.ProcessDeferred → UpdateRange) woła TerrainModify.UpdateArea z wątku obrazu
    // (Update). Gra robi to tylko w wątku symulacji: wspólne obszary (m_surfaceModified) i bufor m_tempSurface nie mają żadnej
    // blokady. Gdy symulacja właśnie aktualizuje drogi lub budynki (np. tuż po wczytaniu miasta), oba wątki zmieniają rozmiar
    // obszaru w trakcie liczenia i TerrainModify.ApplyQuad wychodzi poza bufor (IndexOutOfRangeException – raz u FreeFill, raz
    // w symulacji). FreeFill nie czeka na wynik (i tak odkłada te zakresy na później), więc sam moment przenosimy do kolejki
    // symulacji; kolejka działa też na pauzie. Zakres i wynik bez zmian.
    internal static class ZgodnoscFreeFill
    {
        private delegate void Zakres(float minX, float minZ, float maxX, float maxZ);
        private static bool zalozone;
        private static Zakres aktualizuj;

        internal static void Zastosuj()
        {
            if (zalozone) return;
            MethodInfo metoda = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (z.GetName().Name != "FreeFill") continue;
                var typ = z.GetType("FreeFill.Ground.GroundClear", false);
                if (typ == null) continue;
                metoda = typ.GetMethod("UpdateRange", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null,
                    new[] { typeof(float), typeof(float), typeof(float), typeof(float) }, null);
                if (metoda == null || metoda.ReturnType != typeof(void))
                {
                    Log.Info("FreeFill: nie znaleziono GroundClear.UpdateRange – aktualizacja terenu bez zmian.");
                    return;
                }
                break;
            }
            if (metoda == null) return;
            aktualizuj = (Zakres)Delegate.CreateDelegate(typeof(Zakres), metoda);
            Latki.Harmony.Patch(metoda, prefix: new HarmonyMethod(typeof(ZgodnoscFreeFill), nameof(Przed)));
            zalozone = true;
            Log.Info("FreeFill: aktualizacja terenu przeniesiona do wątku symulacji.");
        }

        private static bool Przed(float minX, float minZ, float maxX, float maxZ)
        {
#if TEST
            if (BezPoprawki) return true;
#endif
            if (!Singleton<SimulationManager>.exists) return true;
            var sm = Singleton<SimulationManager>.instance;
            var watek = sm.m_simulationThread;
            if (watek == null || !watek.IsAlive || Thread.CurrentThread == watek) return true;
            sm.AddAction(() => aktualizuj(minX, minZ, maxX, maxZ));
            return false;
        }

#if TEST
        // Próba wyścigu: co klatkę zakresy FreeFill z wątku obrazu, a w symulacji fala aktualizacji węzłów. 25 s z poprawką, 25 s bez.
        internal static bool BezPoprawki;
        internal sealed class Proba : UnityEngine.MonoBehaviour
        {
            private float czas = -10f;
            private int wywolan, bledow, faza;
            private readonly System.Random los = new System.Random(7);

            private void Update()
            {
                if (aktualizuj == null || faza > 2) return;
                czas += UnityEngine.Time.unscaledDeltaTime;
                if (czas < 0f) return;
                int nowa = czas < 25f ? 1 : czas < 50f ? 2 : 3;
                if (nowa != faza)
                {
                    if (faza > 0) Log.Info("PROBA FreeFill koniec " + (faza == 1 ? "Z POPRAWKA" : "BEZ POPRAWKI") + ": wywolan " + wywolan + ", bledow w watku obrazu " + bledow);
                    faza = nowa; wywolan = bledow = 0; BezPoprawki = faza == 2;
                    if (faza > 2) return;
                    Log.Info("PROBA FreeFill start " + (faza == 1 ? "Z POPRAWKA" : "BEZ POPRAWKI"));
                }
                Singleton<SimulationManager>.instance.AddAction(() =>
                {
                    var nm = Singleton<NetManager>.instance;
                    int n = 0;
                    for (int i = 0; i < 4000 && n < 60; i++)
                    {
                        int w = los.Next(1, 30000);
                        if ((nm.m_nodes.m_buffer[w].m_flags & NetNode.Flags.Created) == 0) continue;
                        nm.m_updatedNodes[w >> 6] |= 1uL << (w & 63); n++;
                    }
                    nm.m_nodesUpdated = true;
                });
                for (int i = 0; i < 4; i++)
                {
                    float x = UnityEngine.Random.Range(-4000f, 4000f), z = UnityEngine.Random.Range(-4000f, 4000f), r = UnityEngine.Random.Range(20f, 300f);
                    wywolan++;
                    try { aktualizuj(x, z, x + r, z + r); } catch (Exception e) { if (bledow++ < 3) Log.Info("PROBA FreeFill blad: " + e); }
                }
            }
        }
#endif
    }
}
