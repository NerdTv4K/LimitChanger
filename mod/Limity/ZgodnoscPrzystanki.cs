using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // 17.12: Stops and Stations (1776052533, PassengerCountLimiter; ten sam kod jest w Improved Public Transport 3/4) liczy
    // pasażerów na przystankach w tablicy ushort[32768], indeks = numer węzła. W pełnym trybie węzłów jest 262 144:
    // 1. wersja samodzielna i IPT 3 wychodzą poza tablicę przy przystanku z wyższym numerem, IPT 4 taki przystanek pomija;
    // 2. limit oczekujących sprawdza 16 × 4096 = 65 536 postaci, więc postaci z wyższymi numerami nie dotyczył;
    // 3. liczenie przegląda całą tablicę postaci w KAŻDYM ticku (także na pauzie) – przy 262 144 miejscach cztery razy dłużej.
    // Tu: tablica do liczby węzłów, sprawdzanie całej tablicy postaci w 16 klatkach, a liczenie po 1/4 tablicy na tick –
    // czyli tyle pracy co w zwykłej grze; liczba pasażerów jest odświeżana co 4 ticki zamiast co tick.
    internal static class ZgodnoscPrzystanki
    {
        private const int Krok = 4096, Porcji = 4;
        private const CitizenInstance.Flags NaTransport = (CitizenInstance.Flags)0x8200;
        private static readonly HashSet<MethodBase> zalozone = new HashSet<MethodBase>();
        private static FieldInfo poleLicznik;
        private static MethodInfo ustawienia;
        private static ushort[] nowe;
        private static int porcja;

        internal static void Zastosuj()
        {
            if (!Gra.Przerobiona) return;
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n = z.GetName().Name;
                if (n != "StopsAndStations") continue; // IPT 3/4: nie sprawdzone w grze, zostają bez zmian
                var typ = z.GetType("StopsAndStations.PassengerCountLimiter", false);
                var ctor = typ?.GetConstructor(F, null, Type.EmptyTypes, null);
                var klatka = typ?.GetMethod("OnBeforeSimulationFrame", F, null, Type.EmptyTypes, null);
                var tik = typ?.GetMethod("OnBeforeSimulationTick", F, null, Type.EmptyTypes, null);
                if (ctor == null || klatka == null || tik == null || !zalozone.Add(ctor)) continue;
                Latki.Harmony.Patch(ctor, postfix: new HarmonyMethod(typeof(ZgodnoscPrzystanki), nameof(PoUtworzeniu)));
                Latki.Harmony.Patch(klatka, transpiler: new HarmonyMethod(typeof(ZgodnoscPrzystanki), nameof(CalaTablica)));
                var licznik = typ.GetField("passengerCount", F);
                var ust = typ.GetProperty("Configuration", F) ?? typ.GetProperty("Settings", F);
                // IPT 4 liczy już po kawałku i nie ma pola passengerCount.
                if (licznik != null && licznik.FieldType == typeof(ushort[]) && ust != null && poleLicznik == null)
                {
                    poleLicznik = licznik; ustawienia = ust.GetGetMethod(true);
                    Latki.Harmony.Patch(tik, prefix: new HarmonyMethod(typeof(ZgodnoscPrzystanki), nameof(Tik)));
                }
                Log.Info(n + ": passengers at stops counted for all nodes.");
            }
        }

        private static void PoUtworzeniu(object __instance)
        {
            int wezlow = Singleton<NetManager>.instance.m_nodes.m_buffer.Length;
            foreach (var f in __instance.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (f.FieldType == typeof(ushort[]) && f.Name.StartsWith("passengerCount") && f.GetValue(__instance) is ushort[] t && t.Length < wezlow)
                    f.SetValue(__instance, new ushort[wezlow]);
            porcja = 0;
        }

        internal static IEnumerable<CodeInstruction> CalaTablica(IEnumerable<CodeInstruction> instructions)
        {
            var lista = new List<CodeInstruction>(instructions);
            int ile = 0;
            for (int i = 0; i + 1 < lista.Count; i++)
                if (lista[i].opcode == OpCodes.Ldc_I4 && lista[i].operand is int v && v == Krok && lista[i + 1].opcode == OpCodes.Mul)
                { lista[i].opcode = OpCodes.Call; lista[i].operand = AccessTools.Method(typeof(ZgodnoscPrzystanki), nameof(PostaciNaKlatke)); ile++; }
            if (ile != 2) Log.Info("PassengerCountLimiter: expected 2 ranges, found " + ile + ".");
            return lista;
        }

        internal static int PostaciNaKlatke() => Singleton<CitizenManager>.instance.m_instances.m_buffer.Length >> 4;

        private static bool Tik(object __instance)
        {
            if (ustawienia.Invoke(ustawienia.IsStatic ? null : __instance, null) == null) return true;
            var postacie = Singleton<CitizenManager>.instance.m_instances.m_buffer;
            var trasy = Singleton<PathManager>.instance.m_pathUnits.m_buffer;
            var nm = Singleton<NetManager>.instance;
            var odcinki = nm.m_segments.m_buffer;
            // Licznik utworzony przed naszą łatką konstruktora – tablica jeszcze za mała.
            if (((ushort[])poleLicznik.GetValue(__instance)).Length < nm.m_nodes.m_buffer.Length) poleLicznik.SetValue(__instance, new ushort[nm.m_nodes.m_buffer.Length]);
            if (nowe == null || nowe.Length != nm.m_nodes.m_buffer.Length) { nowe = new ushort[nm.m_nodes.m_buffer.Length]; porcja = 0; }
            if (porcja == 0) Array.Clear(nowe, 0, nowe.Length);
            int ile = postacie.Length / Porcji, od = porcja * ile;
            for (int i = od; i < od + ile; i++)
            {
                uint trasa = postacie[i].m_path;
                if (trasa == 0 || (postacie[i].m_flags & NaTransport) != NaTransport) continue;
                var miejsce = trasy[trasa].GetPosition(postacie[i].m_pathPositionIndex >> 1);
                nowe[odcinki[miejsce.m_segment].m_startNode]++;
            }
            if (++porcja < Porcji) return false;
            porcja = 0;
            var stare = (ushort[])poleLicznik.GetValue(__instance);
            poleLicznik.SetValue(__instance, nowe);
            nowe = stare;
            return false;
        }
    }
}
