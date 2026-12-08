using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.IO;
using ColossalFramework.UI;

namespace LimityBezGranic
{
    // Wybór gracza: które limity podnosić. Plik LimityBezGranic_limity.txt („klucz=0/1”), domyślnie wszystkie włączone.
    // Limity zakładamy przy starcie gry (podmiana stałych w metodach gry), więc zmiana działa od następnego uruchomienia.
    // Grupy, a nie pojedyncze tablice, bo część limitów zależy od siebie:
    //  drogi      = odcinki + węzły + pasy ruchu (więcej dróg bez pasów → brak miejsca na pasy nowych dróg),
    //  mieszkancy = mieszkańcy + jednostki mieszkańców (jednostki trzymają mieszkańców w budynkach i pojazdach).
    // W pełnym trybie łatka PatchLoadera przerabia numery budynków, dróg i pojazdów w grze i w innych modach (TM:PE…) –
    // tablice gry muszą mieć wtedy nowe rozmiary, więc tych trzech grup nie da się wyłączyć.
    internal static class Wybor
    {
        internal static readonly string[] Klucze = { "budynki", "drogi", "pojazdy", "zaparkowane", "mieszkancy", "postacie", "sciezki", "drzewa", "propy", "linie" };
        private static readonly HashSet<string> WPelnymZawsze = new HashSet<string> { "budynki", "drogi", "pojazdy", "zaparkowane" };

        private static string Plik => Path.Combine(DataLocation.localApplicationData, "LimityBezGranic_limity.txt");

        // Stan z chwili startu gry (tak założono łatki) i stan zapisany (zmiany od następnego uruchomienia).
        private static Dictionary<string, bool> przyStarcie;

        private static Dictionary<string, bool> Czytaj()
        {
            var d = new Dictionary<string, bool>();
            foreach (var k in Klucze) d[k] = true;
            try
            {
                if (File.Exists(Plik))
                    foreach (var linia in File.ReadAllLines(Plik))
                    {
                        int r = linia.IndexOf('=');
                        if (r <= 0) continue;
                        string k = linia.Substring(0, r).Trim();
                        if (d.ContainsKey(k)) d[k] = linia.Substring(r + 1).Trim() != "0";
                    }
            }
            catch (Exception e) { Log.Blad("Wybór limitów – odczyt: " + e.Message); }
            return d;
        }

        internal static bool Zablokowany(string klucz) => Gra.Przerobiona && WPelnymZawsze.Contains(klucz);

        // Czy limit ma być podniesiony w tej sesji gry (wg pliku z chwili startu).
        internal static bool Wlaczony(string klucz)
        {
            if (Zablokowany(klucz)) return true;
            if (przyStarcie == null) przyStarcie = Czytaj();
            return !przyStarcie.TryGetValue(klucz, out bool v) || v;
        }

        // Wyłączony przez gracza (a nie np. przez inny mod, który przejął limit).
        internal static bool WylaczonyPrzezGracza(string klucz) => !Wlaczony(klucz);

        internal static bool Zapisany(string klucz)
        {
            if (Zablokowany(klucz)) return true;
            var d = Czytaj();
            return !d.TryGetValue(klucz, out bool v) || v;
        }

        internal static void Ustaw(string klucz, bool wartosc)
        {
            var d = Czytaj();
            d[klucz] = wartosc;
            try
            {
                var linie = new List<string>();
                foreach (var k in Klucze) linie.Add(k + "=" + (d[k] ? "1" : "0"));
                File.WriteAllLines(Plik, linie.ToArray());
            }
            catch (Exception e) { Log.Blad("Wybór limitów – zapis: " + e.Message); }
            try
            {
                if (UIView.library != null)
                    NerdTVWspolne.Komunikat.Pokaz("Limit Changer", Jezyk.T("wybor_restart"));
            }
            catch { }
        }

        internal static void Uwaga(string klucz)
        {
            string uwaga = Jezyk.T("uwaga_wylaczony", Jezyk.T("wybor_" + klucz));
            if (!Siatka.Uwagi.Contains(uwaga)) Siatka.Uwagi.Add(uwaga);
            Log.Info(uwaga);
        }

        // Które grupy są potrzebne do odczytu zapisu (wg znaczników w metadanych), a gracz je wyłączył.
        internal static List<string> BrakujaceDlaZapisu(Dictionary<string, bool> znaczniki)
        {
            var wynik = new List<string>();
            if (znaczniki == null) return wynik;
            foreach (var kv in znaczniki)
            {
                if (!kv.Value) continue;
                // Znacznik More Vehicles = obie tablice pojazdów 65 536, ale gdy zapis ma osobne znaczniki tablic
                // (od 1.0.19), liczą się tylko one.
                if (kv.Key == Pojazdy.KluczStarego)
                {
                    if (znaczniki.ContainsKey(Pojazdy.KluczW) || znaczniki.ContainsKey(Pojazdy.KluczZ)) continue;
                    foreach (var g in new[] { "pojazdy", "zaparkowane" })
                        if (WylaczonyPrzezGracza(g) && !wynik.Contains(g)) wynik.Add(g);
                    continue;
                }
                string k = GrupaZnacznika(kv.Key);
                if (k != null && WylaczonyPrzezGracza(k) && !wynik.Contains(k)) wynik.Add(k);
            }
            return wynik;
        }

        private static string GrupaZnacznika(string klucz)
        {
            if (klucz == Pojazdy.KluczZ) return "zaparkowane";
            if (klucz == "User/More CitizenUnits x2") return "mieszkancy";
            if (klucz == "User/More PathUnits x2") return "sciezki";
            const string p = "User/Limity Bez Granic/";
            if (!klucz.StartsWith(p, StringComparison.Ordinal)) return null;
            string n = klucz.Substring(p.Length);
            int spacja = n.LastIndexOf(' ');
            if (spacja > 0) n = n.Substring(0, spacja);
            switch (n)
            {
                case "Budynki": return "budynki";
                case "Odcinki": case "Wezly": case "Pasy": return "drogi";
                case "Pojazdy": return "pojazdy";
                case "Mieszkancy": case "Jednostki": return "mieszkancy";
                case "Postacie": return "postacie";
                case "Sciezki": return "sciezki";
                case "Drzewa": return "drzewa";
                case "Propy": return "propy";
                case "Linie": return "linie";
                default: return null;
            }
        }
    }
}
