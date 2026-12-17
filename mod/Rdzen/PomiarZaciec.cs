using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Emit;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // 17.12 (GitHub #10): gracz ma w pełnym trybie zatrzymanie symulacji co kilkanaście sekund, a log nie mówi skąd.
    // Mierzymy czas każdego menedżera gry, rozszerzeń modów i kolejki akcji w kroku symulacji. Gdy krok trwa ponad 300 ms,
    // jeden wpis w logu: ile trwał, co zajęło najwięcej i czy w tym czasie gra sprzątała pamięć. Najwyżej 40 wpisów na miasto.
    // Nic nie zmienia w działaniu gry.
    internal static class PomiarZaciec
    {
        private const double ProgMs = 300.0;
        private const int MaksWpisow = 40;
        private static int wpisow, gcPrzed;
        private static long start, najdluzej, gotowe;
        private static string kto = "";
        private static bool zalozone;

        internal static void Zastosuj()
        {
            if (zalozone || !Gra.Przerobiona) return;
            var krok = AccessTools.Method(typeof(SimulationManager), "SimulationStep", Type.EmptyTypes);
            Latki.Harmony.Patch(krok,
                prefix: new HarmonyMethod(typeof(PomiarZaciec), nameof(Przed)),
                postfix: new HarmonyMethod(typeof(PomiarZaciec), nameof(Po)),
                transpiler: new HarmonyMethod(typeof(PomiarZaciec), nameof(Podmien)));
            zalozone = true;
        }

        internal static void NoweMiasto() { wpisow = 0; gotowe = Stopwatch.GetTimestamp() + 30 * Stopwatch.Frequency; }

        private static void Przed()
        {
            najdluzej = 0; kto = "";
            gcPrzed = GC.CollectionCount(0);
            start = Stopwatch.GetTimestamp();
        }

        private static void Po()
        {
            long teraz = Stopwatch.GetTimestamp();
            double ms = (teraz - start) * 1000.0 / Stopwatch.Frequency;
            if (ms < ProgMs || gotowe == 0 || teraz < gotowe || wpisow >= MaksWpisow) return;
            wpisow++;
            Log.Info("Simulation stall " + ms.ToString("F0") + " ms, longest: " + kto + " " + (najdluzej * 1000.0 / Stopwatch.Frequency).ToString("F0")
                + " ms, memory cleanups: " + (GC.CollectionCount(0) - gcPrzed) + ", frame " + Singleton<SimulationManager>.instance.m_currentFrameIndex
                + ", heap " + GC.GetTotalMemory(false) / 1048576 + " MB");
        }

        private static void Zapamietaj(long od, object co)
        {
            long d = Stopwatch.GetTimestamp() - od;
            if (d <= najdluzej) return;
            najdluzej = d;
            kto = co is string s ? s : co.GetType().Name;
        }

        internal static void Menedzer(ISimulationManager m, int podkrok) { long t = Stopwatch.GetTimestamp(); m.SimulationStep(podkrok); Zapamietaj(t, m); }
        internal static void Akcja(AsyncTaskBase a) { long t = Stopwatch.GetTimestamp(); a.Execute(); Zapamietaj(t, "queued action"); }
        internal static void TikPrzed(ThreadingWrapper w) { long t = Stopwatch.GetTimestamp(); w.OnBeforeSimulationTick(); Zapamietaj(t, "mods OnBeforeSimulationTick"); }
        internal static void TikPo(ThreadingWrapper w) { long t = Stopwatch.GetTimestamp(); w.OnAfterSimulationTick(); Zapamietaj(t, "mods OnAfterSimulationTick"); }
        internal static void KlatkaPrzed(ThreadingWrapper w) { long t = Stopwatch.GetTimestamp(); w.OnBeforeSimulationFrame(); Zapamietaj(t, "mods OnBeforeSimulationFrame"); }
        internal static void KlatkaPo(ThreadingWrapper w) { long t = Stopwatch.GetTimestamp(); w.OnAfterSimulationFrame(); Zapamietaj(t, "mods OnAfterSimulationFrame"); }

        internal static IEnumerable<CodeInstruction> Podmien(IEnumerable<CodeInstruction> instructions)
        {
            var na = new Dictionary<System.Reflection.MethodBase, string>
            {
                { AccessTools.Method(typeof(ISimulationManager), "SimulationStep"), nameof(Menedzer) },
                { AccessTools.Method(typeof(AsyncTaskBase), "Execute"), nameof(Akcja) },
                { AccessTools.Method(typeof(ThreadingWrapper), "OnBeforeSimulationTick"), nameof(TikPrzed) },
                { AccessTools.Method(typeof(ThreadingWrapper), "OnAfterSimulationTick"), nameof(TikPo) },
                { AccessTools.Method(typeof(ThreadingWrapper), "OnBeforeSimulationFrame"), nameof(KlatkaPrzed) },
                { AccessTools.Method(typeof(ThreadingWrapper), "OnAfterSimulationFrame"), nameof(KlatkaPo) },
            };
            int ile = 0;
            foreach (var i in instructions)
            {
                if ((i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && i.operand is System.Reflection.MethodBase m && na.TryGetValue(m, out var nasza))
                {
                    i.opcode = OpCodes.Call;
                    i.operand = AccessTools.Method(typeof(PomiarZaciec), nasza);
                    ile++;
                }
                yield return i;
            }
            Log.Info("Simulation stall meter: " + ile + " of 6 places.");
        }
    }
}
