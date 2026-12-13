using System;
using System.Reflection;
using HarmonyLib;

namespace LimityBezGranic
{
    // Traffic Congestion Report (Workshop 1651036644) zapisuje dla KAŻDEGO odcinka 6 bajtów w czterech blokach po kolei:
    // [ushort × N][byte × N][ushort × N][byte × N], bez liczby elementów. W pełnym trybie przeróbka powiększa jego tablice
    // i bufor (13.12, GitHub #9: wcześniej rósł tylko N, bufor 221 184 B zostawał → błąd zapisu). Zapis zrobiony przy
    // starym N (36 864 albo 65 536 z trybu podstawowego) przerobiony mod czytałby z przesunięciem – tu przed odczytem
    // przekładamy bloki w nowy rozmiar (brakujące odcinki = 0).
    internal static class ZgodnoscTcr
    {
        private static bool zalozone;

        internal static void Zastosuj()
        {
            if (zalozone) return;
            Assembly tcr = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "TrafficCongestionReport") { tcr = z; break; }
            var typ = tcr?.GetType("TrafficCongestionReport.Util.MainDataStore", false);
            var metoda = typ?.GetMethod("load", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (metoda == null) return;
            zalozone = true;
            Latki.Harmony.Patch(metoda, prefix: new HarmonyMethod(typeof(ZgodnoscTcr), nameof(Przed)));
            Log.Info("Traffic Congestion Report: odczyt zapisów w innych rozmiarach włączony.");
        }

        private static void Przed(MethodBase __originalMethod)
        {
            try
            {
                var typ = __originalMethod.DeclaringType;
                var pBufor = typ.GetField("saveData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var tablica = typ.GetField("trafficBuffer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as Array;
                var dane = pBufor?.GetValue(null) as byte[];
                if (dane == null || tablica == null) return;
                int n = tablica.Length;
                if (dane.Length >= 6 * n || dane.Length % 6 != 0) return;   // zapis w obecnym rozmiarze albo nieznany format
                int stare = dane.Length / 6;
                var nowe = new byte[6 * n];
                // Bloki: 2 B × N, 1 B × N, 2 B × N, 1 B × N.
                int[] szer = { 2, 1, 2, 1 };
                int zr = 0, cel = 0;
                foreach (int s in szer)
                {
                    Buffer.BlockCopy(dane, zr, nowe, cel, s * stare);
                    zr += s * stare;
                    cel += s * n;
                }
                pBufor.SetValue(null, nowe);
                Log.Info("Traffic Congestion Report: zapis dla " + stare + " odcinków – przeniesiony do " + n + ".");
            }
            catch (Exception e) { Log.Blad("Traffic Congestion Report (odczyt): " + e.Message); }
        }
    }
}
