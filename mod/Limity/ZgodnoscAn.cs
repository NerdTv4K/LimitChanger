using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace LimityBezGranic
{
    // Adaptive Networks zapisuje dane dla KAŻDEGO odcinka, końca odcinka i węzła (bez liczby elementów). Zapisy zrobione
    // przy starych rozmiarach (36 864 / 73 728 / 32 768 – AN bez przeróbki) przerobiony AN czytał jako 262 144 / 524 288 /
    // 262 144 → odczyt się rozjeżdżał („Assertion failed: expected 1048576 > 4294967295 | LaneBuffer.Length > n”) i dane AN
    // przepadały. Tu rozpoznajemy format po położeniu liczby pasów w strumieniu i czytamy go w rozmiar, w jakim go zapisano.
    // To samo dla miast z More Network Capacity (65 024 / 130 048 / 65 024).
    internal static class ZgodnoscAn
    {
        private const int StareOdcinki = 36864, StareKonce = 73728, StareWezly = 32768;
        private static bool zalozone;

        internal static void Zastosuj()
        {
            if (zalozone) return;
            Assembly an = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "AdaptiveRoads") { an = z; break; }
            var typ = an?.GetType("AdaptiveRoads.Manager.NetworkExtensionManager", false);
            var metoda = typ?.GetMethod("DeserializeImp", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (metoda == null) return;
            zalozone = true;
            Latki.Harmony.Patch(metoda, prefix: new HarmonyMethod(typeof(ZgodnoscAn), nameof(Przed)), postfix: new HarmonyMethod(typeof(ZgodnoscAn), nameof(Po)));
            Log.Info("Adaptive Networks: odczyt zapisów w innych rozmiarach włączony.");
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

        // Rozmiary (odcinki, końce odcinków, węzły), w jakich inne wersje zapisały dane AN.
        private static readonly int[] RozmiaryStare = { StareOdcinki, StareKonce, StareWezly };
        private static readonly int[] RozmiaryMnc = { (int)Siatka.RozmiarMnc, 2 * (int)Siatka.RozmiarMnc, (int)Siatka.RozmiarMnc };
        // 11.12 (GitHub #7): miasto zapisane w trybie podstawowym LC (sieć 65 536 – AN bez przeróbki bierze rozmiar z gry), potem
        // wczytane w pełnym trybie → tego rozmiaru brakowało na liście i AN zgłaszał „LaneBuffer.Length > n”, gubiąc swoje dane.
        private static readonly int[] RozmiaryPodstawowe = { 65536, 131072, 65536 };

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
                // Kandydaci: zapis z More Network Capacity oraz – przy przerobionym AN – stary rozmiar gry.
                var kandydaci = new List<int[]>();
                if (Siatka.WczytanoMnc && odc.Length != RozmiaryMnc[0]) kandydaci.Add(RozmiaryMnc);
                if (Gra.Przerobiona && odc.Length > StareOdcinki) kandydaci.Add(RozmiaryStare);
                if (Gra.Przerobiona && odc.Length > RozmiaryPodstawowe[0]) kandydaci.Add(RozmiaryPodstawowe);
                if (kandydaci.Count == 0) return;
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
                    uint? nN = Liczba(st, nowy);
                    if (nN.HasValue && nN.Value < pasy.Length) return; // zapis w obecnym rozmiarze
                    foreach (var r in kandydaci)
                    {
                        long poz = p0 + 4L * r[0] + (long)koniec * r[1] + 4L * r[2];
                        uint? n = Liczba(st, poz);
                        if (!n.HasValue || n.Value >= pasy.Length) continue;
                        var stan = new Stan { Pola = new[] { pOdc, pKon, pWez }, Duze = new[] { odc, kon, wez }, Male = new Array[3] };
                        for (int k = 0; k < 3; k++)
                        {
                            stan.Male[k] = Array.CreateInstance(stan.Duze[k].GetType().GetElementType(), r[k]);
                            Array.Copy(stan.Duze[k], stan.Male[k], Math.Min(r[k], stan.Duze[k].Length));
                            stan.Pola[k].SetValue(__instance, stan.Male[k]);
                        }
                        __state = stan;
                        Log.Info("Adaptive Networks: zapis w rozmiarze " + r[0] + " odcinków / " + r[2] + " węzłów – wczytuję go w ten rozmiar i przenoszę.");
                        return;
                    }
                }
                // Diagnostyka (GitHub #7): co leży w miejscach liczby pasów dla każdego znanego rozmiaru – do rozpoznania formatu z logu gracza.
                var diag = new List<string>();
                foreach (int koniec in rozmiary)
                {
                    diag.Add("obecny/" + koniec + ": " + Liczba(st, p0 + 4L * odc.Length + (long)koniec * kon.Length + 4L * wez.Length));
                    foreach (var r in new[] { RozmiaryStare, RozmiaryMnc, RozmiaryPodstawowe })
                        diag.Add(r[0] + "/" + koniec + ": " + Liczba(st, p0 + 4L * r[0] + (long)koniec * r[1] + 4L * r[2]));
                }
                Log.Blad("Adaptive Networks: nie rozpoznano rozmiaru danych w zapisie (" + string.Join(", ", diag.ToArray()) + ", długość " + (st.Length - p0) + ").");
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
                    Array.Copy(stan.Male[k], stan.Duze[k], Math.Min(stan.Male[k].Length, stan.Duze[k].Length));
                    stan.Pola[k].SetValue(__instance, stan.Duze[k]);
                    if (stan.Male[k].Length > stan.Duze[k].Length)
                        Log.Blad("Adaptive Networks: tablica " + stan.Pola[k].Name + " ma " + stan.Duze[k].Length + " miejsc, zapis " + stan.Male[k].Length + " – dane powyżej przepadają (włącz pełny tryb).");
                }
            }
            catch (Exception e) { Log.Blad("Adaptive Networks (przeniesienie): " + e.Message); }
        }
    }
}
