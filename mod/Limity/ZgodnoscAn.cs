using System;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace LimityBezGranic
{
    // Adaptive Networks zapisuje dane dla KAŻDEGO odcinka, końca odcinka i węzła (bez liczby elementów). Zapisy zrobione
    // przy starych rozmiarach (36 864 / 73 728 / 32 768 – AN bez przeróbki) przerobiony AN czytał jako 262 144 / 524 288 /
    // 262 144 → odczyt się rozjeżdżał („Assertion failed: expected 1048576 > 4294967295 | LaneBuffer.Length > n”) i dane AN
    // przepadały. Tu rozpoznajemy format po położeniu liczby pasów w strumieniu i czytamy stary format w stare rozmiary.
    internal static class ZgodnoscAn
    {
        private const int StareOdcinki = 36864, StareKonce = 73728, StareWezly = 32768;
        private static bool zalozone;

        internal static void Zastosuj()
        {
            if (zalozone || !Gra.Przerobiona) return;
            Assembly an = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "AdaptiveRoads") { an = z; break; }
            var typ = an?.GetType("AdaptiveRoads.Manager.NetworkExtensionManager", false);
            var metoda = typ?.GetMethod("DeserializeImp", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (metoda == null) return;
            zalozone = true;
            Latki.Harmony.Patch(metoda, prefix: new HarmonyMethod(typeof(ZgodnoscAn), nameof(Przed)), postfix: new HarmonyMethod(typeof(ZgodnoscAn), nameof(Po)));
            Log.Info("Adaptive Networks: odczyt zapisów ze starymi rozmiarami włączony.");
        }

        private sealed class Stan { public FieldInfo[] Pola; public Array[] Duze; public Array[] Male; }

        private static Array Tablica(object inst, string nazwa, out FieldInfo pole)
        {
            pole = inst.GetType().GetField(nazwa, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return pole?.GetValue(inst) as Array;
        }

        private static uint? Liczba(MemoryStream st, long poz)
        {
            if (poz < 0 || poz + 4 > st.Length) return null;
            long stara = st.Position;
            try
            {
                st.Position = poz;
                var b = new byte[4];
                if (st.Read(b, 0, 4) != 4) return null;
                return BitConverter.ToUInt32(b, 0);
            }
            finally { st.Position = stara; }
        }

        private static void Przed(object __instance, object s, ref object __state)
        {
            try
            {
                var st = s.GetType().GetField("Stream")?.GetValue(s) as MemoryStream;
                var odc = Tablica(__instance, "SegmentBuffer", out var pOdc);
                var kon = Tablica(__instance, "SegmentEndBuffer", out var pKon);
                var wez = Tablica(__instance, "NodeBuffer", out var pWez);
                var pasy = Tablica(__instance, "LaneBuffer", out _);
                if (st == null || odc == null || kon == null || wez == null || pasy == null) return;
                if (odc.Length <= StareOdcinki) return; // AN bez przeróbki – nic do zrobienia
                long p0 = st.Position;
                // Rozmiar końca odcinka: 4 bajty (flagi) lub 8 (flagi + kąt) – zależnie od wersji zapisu; sprawdzamy oba.
                int[] rozmiary = { 8, 4 };
                try
                {
                    var wersja = s.GetType().GetField("Version")?.GetValue(s) as Version;
                    var progT = kon.GetType().GetElementType();
                    var prog = (progT.GetField("DeltaAngleVersion", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null)
                                ?? progT.GetProperty("DeltaAngleVersion", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null)) as Version;
                    if (wersja != null && prog != null) rozmiary = new[] { wersja >= prog ? 8 : 4 };
                }
                catch { }
                foreach (int koniec in rozmiary)
                {
                    long nowy = p0 + 4L * odc.Length + (long)koniec * kon.Length + 4L * wez.Length;
                    long stary = p0 + 4L * StareOdcinki + (long)koniec * StareKonce + 4L * StareWezly;
                    uint? nN = Liczba(st, nowy), nS = Liczba(st, stary);
                    bool okNowy = nN.HasValue && nN.Value < pasy.Length;
                    bool okStary = nS.HasValue && nS.Value < pasy.Length;
                    if (okNowy) return; // zapis w nowym formacie
                    if (!okStary) continue;
                    var stan = new Stan { Pola = new[] { pOdc, pKon, pWez }, Duze = new[] { odc, kon, wez } };
                    stan.Male = new Array[3];
                    int[] stare = { StareOdcinki, StareKonce, StareWezly };
                    for (int k = 0; k < 3; k++)
                    {
                        stan.Male[k] = Array.CreateInstance(stan.Duze[k].GetType().GetElementType(), stare[k]);
                        Array.Copy(stan.Duze[k], stan.Male[k], stare[k]);
                        stan.Pola[k].SetValue(__instance, stan.Male[k]);
                    }
                    __state = stan;
                    Log.Info("Adaptive Networks: zapis w starym rozmiarze (36 864 odcinków) – wczytuję go w stary rozmiar i przenoszę.");
                    return;
                }
            }
            catch (Exception e) { Log.Blad("Adaptive Networks (odczyt): " + e.Message); }
        }

        private static void Po(object __instance, object __state)
        {
            if (!(__state is Stan stan)) return;
            try
            {
                for (int k = 0; k < 3; k++)
                {
                    Array.Copy(stan.Male[k], stan.Duze[k], stan.Male[k].Length);
                    stan.Pola[k].SetValue(__instance, stan.Duze[k]);
                }
            }
            catch (Exception e) { Log.Blad("Adaptive Networks (przeniesienie): " + e.Message); }
        }
    }
}
