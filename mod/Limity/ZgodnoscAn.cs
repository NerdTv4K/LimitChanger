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
                // 14.12 (GitHub #7, 1.0.30): KianCommons SimpleDataSerializer zapisuje liczby BIG-endian (najstarszy bajt
                // pierwszy). Wcześniej czytaliśmy little-endian (BitConverter) – liczba pasów 1 wychodziła 16 777 216, więc
                // żaden rozmiar z pasami AN nie był rozpoznawany (przechodziło tylko n = 0).
                return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
            }
            finally { st.Position = stara; }
        }

        // Czy pod „poz” leży liczba pasów n, a za nią n par (numer pasu, flagi) z rosnącymi numerami < limit pasów
        // (AN zapisuje pasy po kolei). Sprawdzamy do 64 pierwszych – przypadkowe bajty tego nie spełnią.
        private static bool Pasuje(MemoryStream st, long poz, int limitPasow, bool zero = true, bool wszystkie = false)
        {
            uint? n = Liczba(st, poz);
            if (!n.HasValue || n.Value >= limitPasow || (!zero && n.Value == 0)) return false;
            if (poz + 4 + 8L * n.Value > st.Length) return false;
            long poprzedni = -1;
            for (long i = 0; i < (wszystkie ? n.Value : Math.Min(n.Value, 64u)); i++)
            {
                uint? id = Liczba(st, poz + 4 + 8 * i);
                if (!id.HasValue || id.Value >= limitPasow || id.Value <= poprzedni) return false;
                poprzedni = id.Value;
            }
            return true;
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
                // 13.12 (GitHub #7, 1.0.29): zapisy z mieszanymi rozmiarami (np. odcinki 36 864, węzły 65 536 – AN bierze jedne
                // z niezmiennej stałej gry, drugie z tablicy w pamięci). Dokładamy każde połączenie znanych rozmiarów odcinków i węzłów;
                // trafienie sprawdza Pasuje() po rosnących numerach pasów, więc przypadkowa liczba nie przejdzie.
                int[] znaneOdc = { StareOdcinki, (int)Siatka.RozmiarMnc, 65536, odc.Length };
                int[] znaneWez = { StareWezly, StareOdcinki, (int)Siatka.RozmiarMnc, 65536, wez.Length };
                foreach (int so in znaneOdc)
                    foreach (int sw in znaneWez)
                    {
                        if (so == odc.Length && sw == wez.Length) continue;
                        bool jest = false;
                        foreach (var k in kandydaci) if (k[0] == so && k[2] == sw) jest = true;
                        if (!jest) kandydaci.Add(new[] { so, so == odc.Length ? kon.Length : 2 * so, sw });
                    }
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
                    if (Pasuje(st, nowy, pasy.Length)) return; // zapis w obecnym rozmiarze
                }
                foreach (int koniec in rozmiary)
                {
                    foreach (var r in kandydaci)
                    {
                        long poz = p0 + 4L * r[0] + (long)koniec * r[1] + 4L * r[2];
                        if (!Pasuje(st, poz, pasy.Length, false)) continue;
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
                // 13.12 (GitHub #10): zapis w rozmiarze spoza list (np. inny mod zmienił limit sieci) – szukamy liczby pasów
                // w całym strumieniu i wyliczamy rozmiary z tego, co leży za pasami (dane użytkownika: po jednym wpisie na odcinek).
                foreach (int koniec in rozmiary)
                {
                    var r = Skanuj(st, p0, koniec, pasy.Length, s);
                    if (r == null) continue;
                    var stan = new Stan { Pola = new[] { pOdc, pKon, pWez }, Duze = new[] { odc, kon, wez }, Male = new Array[3] };
                    for (int k = 0; k < 3; k++)
                    {
                        stan.Male[k] = Array.CreateInstance(stan.Duze[k].GetType().GetElementType(), r[k]);
                        Array.Copy(stan.Duze[k], stan.Male[k], Math.Min(r[k], stan.Duze[k].Length));
                        stan.Pola[k].SetValue(__instance, stan.Male[k]);
                    }
                    __state = stan;
                    Log.Info("Adaptive Networks: rozmiar zapisu wyliczony z danych – " + r[0] + " odcinków / " + r[2] + " węzłów – wczytuję go w ten rozmiar i przenoszę.");
                    return;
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

        // Czyta wpisy danych użytkownika (dwie tablice int: długość -1 = brak, inaczej długość + wartości) od „poz” do końca
        // strumienia; zwraca ich liczbę, gdy kończą się dokładnie na końcu, inaczej -1.
        private static long WpisyDoKonca(MemoryStream st, long poz)
        {
            long ile = 0;
            while (poz < st.Length)
            {
                for (int t = 0; t < 2; t++)
                {
                    uint? d = Liczba(st, poz);
                    if (!d.HasValue) return -1;
                    int dl = (int)d.Value;
                    if (dl < -1 || dl > 1024) return -1;
                    poz += 4 + (dl > 0 ? 4L * dl : 0);
                }
                ile++;
                if (poz > st.Length) return -1;
            }
            return poz == st.Length ? ile : -1;
        }

        // Szuka położenia liczby pasów, przy którym: wszystkie pasy rosną, a dane za nimi (wersja ≥ 3.8) to dokładnie tyle wpisów,
        // ile odcinków. Z położenia wylicza liczbę węzłów: X = 4·odcinki + koniec·2·odcinki + 4·węzły.
        private static int[] Skanuj(MemoryStream st, long p0, int koniec, int limitPasow, object s)
        {
            Version wersja = null;
            try { wersja = s.GetType().GetField("Version")?.GetValue(s) as Version; } catch { }
            bool daneUz = wersja == null || wersja >= new Version(3, 8);
            for (long poz = p0 + 4; poz + 4 <= st.Length; poz += 4)
            {
                if (!Pasuje(st, poz, limitPasow, false, true)) continue;
                long n = Liczba(st, poz).Value;
                long za = poz + 4 + 8 * n;
                long X = poz - p0;
                if (daneUz)
                {
                    long so = WpisyDoKonca(st, za);
                    if (so < 1024 || so > 1 << 20) continue;
                    long reszta = X - (4 + 2L * koniec) * so;
                    if (reszta < 4096 || reszta % 4 != 0) continue;
                    long sw = reszta / 4;
                    if (sw > 1 << 20) continue;
                    return new[] { (int)so, (int)(2 * so), (int)sw };
                }
                if (za != st.Length) continue;
                foreach (int so in new[] { StareOdcinki, (int)Siatka.RozmiarMnc, 65536, 32768, 49152, 131072, 262144 })
                {
                    long reszta = X - (4 + 2L * koniec) * so;
                    if (reszta >= 4096 && reszta % 4 == 0 && reszta / 4 <= 1 << 20)
                    {
                        long sw = reszta / 4;
                        if (sw % 1024 == 0) return new[] { so, 2 * so, (int)sw };
                    }
                }
            }
            return null;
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
