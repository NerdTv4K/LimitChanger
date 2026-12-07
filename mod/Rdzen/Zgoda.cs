using System;
using System.IO;
using ColossalFramework.IO;
using ColossalFramework.UI;
using UnityEngine;

namespace LimityBezGranic
{
    // Zgoda gracza na pełny tryb (łatka PatchLoadera przerabia grę i podmienia pliki DLL modów, z kopiami oryginałów).
    // Plik LimityBezGranic_zgoda.txt w folderze danych gry: „tak” / „nie”. Brak pliku = jeszcze nie pytano.
    // Łatka czyta go przy starcie gry, więc zmiana działa od następnego uruchomienia.
    internal static class Zgoda
    {
        private static string Plik => Path.Combine(DataLocation.localApplicationData, "LimityBezGranic_zgoda.txt");

        internal static bool Zapytano => File.Exists(Plik);

        internal static bool Udzielona
        {
            get
            {
                try { return File.Exists(Plik) && File.ReadAllText(Plik).Trim().Equals("tak", StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            }
            set
            {
                try { File.WriteAllText(Plik, value ? "tak" : "nie"); }
                catch (Exception e) { Log.Blad("Zapis zgody: " + e.Message); }
                if (!value) PrzywrocOryginaly();
                // Zmiana działa dopiero od następnego uruchomienia gry – mówimy to wprost.
                if (value != Gra.Przerobiona) PokazRestart(value);
            }
        }

        private static void PokazRestart(bool wlaczony)
        {
            try
            {
                if (UIView.library == null) return;
                UIView.library.ShowModal<ExceptionPanel>("ExceptionPanel")
                    .SetMessage("Limit Changer", Jezyk.T(wlaczony ? "restart_wlaczony" : "restart_wylaczony"), false);
            }
            catch (Exception e) { Log.Blad("Okno restartu: " + e.Message); }
        }

        // Przywraca oryginalne DLL innych modów (kopie *.dll.lbg_oryginal) od razu, bez czekania na następny start:
        // po wyłączeniu pełnego trybu albo naszego moda (także przed odinstalowaniem) na dysku nie zostają przerobione pliki.
        // Mody są wczytane do pamięci z bajtów, więc pliki nie są zablokowane.
        internal static void PrzywrocOryginaly()
        {
            var spis = Path.Combine(DataLocation.localApplicationData, "LimityBezGranic_podmienione.txt");
            if (!File.Exists(spis)) return;
            var zostaja = new System.Collections.Generic.List<string>();
            int ile = 0;
            foreach (var linia in File.ReadAllLines(spis))
            {
                int k = linia.LastIndexOf('|');
                if (k <= 0) continue;
                string plik = linia.Substring(0, k), skrot = linia.Substring(k + 1), kopia = plik + ".lbg_oryginal";
                try
                {
                    // Kopię kasujemy tylko po przywróceniu albo gdy plik to już nowa wersja ze Steama (błąd 1.0.15: kopia
                    // znikała zawsze, a przy niezgodnym skrócie przerobiony DLL zostawał i oryginał przepadał).
                    if (!File.Exists(kopia)) continue;
                    if (!File.Exists(plik) || NaszaPrzerobka(plik, kopia, skrot)) { File.Copy(kopia, plik, true); ile++; }
                    else Log.Info("Przywracanie: " + plik + " to już inna wersja (aktualizacja ze Steama) – zostaje");
                    File.Delete(kopia);
                }
                catch (Exception e) { zostaja.Add(linia); Log.Blad("Przywracanie " + plik + ": " + e.Message); }
            }
            try { if (zostaja.Count == 0) File.Delete(spis); else File.WriteAllLines(spis, zostaja.ToArray()); } catch { }
            Log.Info("Przywrócono oryginalne DLL modów: " + ile + (zostaja.Count > 0 ? ", nie udało się: " + zostaja.Count : ""));
        }

        // Jak w łatce: skrót ze spisu, a gdy się nie zgadza – czas zapisu (przeróbka powstaje sekundy po kopii).
        private static bool NaszaPrzerobka(string plik, string kopia, string skrot)
        {
            if (Skrot(File.ReadAllBytes(plik)) == skrot) return true;
            var roznica = File.GetLastWriteTimeUtc(plik) - File.GetLastWriteTimeUtc(kopia);
            return roznica >= TimeSpan.FromSeconds(-5) && roznica <= TimeSpan.FromMinutes(2);
        }

        private static string Skrot(byte[] b)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(b)).Replace("-", "");
        }

        internal static string Tytul => Jezyk.T("zgoda_tytul");

        internal static string Opis => Jezyk.T("zgoda_opis");

        private static GameObject obiekt;

        // Okno z pytaniem w menu głównym (tylko raz, dopóki gracz nie odpowie).
        internal static void PytajWMenu()
        {
            // Bez PatchLoadera pełny tryb nie zadziała – wtedy nie pytamy.
            if (Zapytano || obiekt != null || !Latki.WlaczonyZestaw("PatchLoaderMod")) return;
            obiekt = new GameObject("LimityBezGranic_Zgoda");
            obiekt.AddComponent<OknoZgody>();
            UnityEngine.Object.DontDestroyOnLoad(obiekt);
        }

        internal static void Usun()
        {
            if (obiekt != null) UnityEngine.Object.Destroy(obiekt);
            obiekt = null;
        }

        private sealed class OknoZgody : MonoBehaviour
        {
            private float czas;

            private void Update()
            {
                czas += Time.unscaledDeltaTime;
                // Najpierw okno powitalne – pytanie o pełny tryb dopiero po jego zamknięciu.
                if (czas < 2f || Powitanie.Otwarte || UIView.library == null || UIView.GetAView() == null) return;
                enabled = false;
                try
                {
                    var panel = UIView.library.ShowModal<ConfirmPanel>("ConfirmPanel", (komponent, wynik) =>
                    {
                        Udzielona = wynik == 1;
                        Log.Info("Pełny tryb: " + (wynik == 1 ? "włączony (od następnego uruchomienia gry)" : "odrzucony"));
                        Usun();
                    });
                    panel.SetMessage(Tytul, Opis);
                }
                catch (Exception e) { Log.Blad("Okno zgody: " + e); Usun(); }
            }
        }
    }
}
