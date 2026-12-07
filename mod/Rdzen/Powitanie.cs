using System.IO;
using ColossalFramework.IO;
using NerdTVWspolne;

namespace LimityBezGranic
{
    // Okno powitalne: wpis Limit Changer we WSPÓLNYM oknie modów NerdTV (_ModWspolne\WspolnePowitanie.cs),
    // żeby gracz z kilkoma naszymi modami zamykał jedno okno, a nie kilka.
    // Znacznik: plik LimityBezGranic_powitanie.txt – wersja zamknięta „Nie pokazuj więcej”. Inna wersja = aktualizacja:
    // wpis wraca (mimo wcześniejszego wyboru) z listą zmian.
    internal static class Powitanie
    {
        private static string Plik => Path.Combine(DataLocation.localApplicationData, "LimityBezGranic_powitanie.txt");
        private static readonly string Wersja = typeof(Powitanie).Assembly.GetName().Version.ToString(3);
        private static string Zapisana { get { try { return File.Exists(Plik) ? File.ReadAllText(Plik).Trim() : null; } catch { return null; } } }
        internal static bool Pokazano => Zapisana == Wersja;
        internal static bool Otwarte => WspolnePowitanie.Zgloszone;
        private static bool zgloszone;

        internal static void PokazWMenu()
        {
            var zapisana = Zapisana;
            if (zapisana == Wersja || zgloszone) return;
            zgloszone = true;
            WspolnePowitanie.Zglos("Limit Changer", Wersja, zapisana != null, () => Jezyk.T("zmiany"),
                () => new[] { Jezyk.T("powitanie_1"), Jezyk.T("powitanie_2"), Jezyk.T("powitanie_3") },
                () => File.WriteAllText(Plik, Wersja),
                () => new TekstyOkna
                {
                    Witaj = Jezyk.T("powitanie_tytul"),
                    // aktualizacja_tytul ma wersję w {0}; wspólne okno podaje (nazwa, wersja) → wersja to {1}.
                    Zaktualizowano = Jezyk.T("aktualizacja_tytul", "{1}"),
                    WitajWiele = Jezyk.T("nerdtv_witaj_wiele"),
                    AktualizacjeWiele = Jezyk.T("nerdtv_aktualizacje_wiele"),
                    CoNowego = Jezyk.T("aktualizacja_co"),
                    Nowy = Jezyk.T("nerdtv_nowy"),
                    Pozniej = Jezyk.T("powitanie_pozniej"),
                    NiePokazuj = Jezyk.T("powitanie_nie_pokazuj"),
                });
        }

        internal static void Usun()
        {
            zgloszone = false;
            WspolnePowitanie.Usun();
        }
    }
}
