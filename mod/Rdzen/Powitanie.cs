using System;
using System.IO;
using ColossalFramework.IO;
using ColossalFramework.UI;
using UnityEngine;

namespace LimityBezGranic
{
    // Okno powitalne (raz, w menu głównym, w zielonym stylu NerdTV): jak Limit Changer współpracuje z innymi modami.
    // Znacznik: plik LimityBezGranic_powitanie.txt w folderze danych gry.
    internal static class Powitanie
    {
        private static string Plik => Path.Combine(DataLocation.localApplicationData, "LimityBezGranic_powitanie.txt");
        // W pliku zapisujemy wersję, przy której okno zamknięto „Nie pokazuj więcej”. Inna wersja = aktualizacja:
        // okno wraca (mimo wcześniejszego wyboru) z listą zmian.
        private static readonly string Wersja = typeof(Powitanie).Assembly.GetName().Version.ToString(3);
        private static string Zapisana { get { try { return File.Exists(Plik) ? File.ReadAllText(Plik).Trim() : null; } catch { return null; } } }
        internal static bool Pokazano => Zapisana == Wersja;
        private static bool Aktualizacja => Zapisana != null && Zapisana != Wersja;
        internal static bool Otwarte => obiekt != null;
        private const string Discord = "https://discord.gg/hbre7TtP";

        private static GameObject obiekt;

        internal static void PokazWMenu()
        {
            if (Pokazano || obiekt != null) return;
            obiekt = new GameObject("LimityBezGranic_Powitanie");
            obiekt.AddComponent<Czekaj>();
            UnityEngine.Object.DontDestroyOnLoad(obiekt);
        }

        internal static void Usun()
        {
            if (obiekt != null) UnityEngine.Object.Destroy(obiekt);
            obiekt = null;
        }

        private static void Zamknij(UIPanel okno, bool zapamietaj = true)
        {
            if (zapamietaj) try { File.WriteAllText(Plik, Wersja); } catch { }
            try { if (okno != null && UIView.GetModalComponent() == okno) UIView.PopModal(); } catch { }
            if (okno != null) UnityEngine.Object.Destroy(okno.gameObject);
            Usun();
        }

        private sealed class Czekaj : MonoBehaviour
        {
            private float czas;

            private void Update()
            {
                czas += Time.unscaledDeltaTime;
                // Dopiero gdy menu jest gotowe: gra nie wczytuje już nic (inaczej przez chwilę nie reaguje na kliknięcia).
                if (czas < 4f || UIView.GetAView() == null) return;
                if (ColossalFramework.Singleton<LoadingManager>.exists && ColossalFramework.Singleton<LoadingManager>.instance.m_currentlyLoading) { czas = 2f; return; }
                enabled = false;
                try { Zbuduj(); }
                catch (Exception e) { Log.Blad("Okno powitalne: " + e); Usun(); }
            }
        }

        // Kolory wspólnego stylu NerdTV (zielony „miejski”).
        private static readonly Color32 TloOkna = new Color32(31, 42, 34, 255);
        private static readonly Color32 TloNaglowka = new Color32(59, 109, 17, 255);
        private static readonly Color32 TloStopki = new Color32(24, 33, 26, 255);
        private static readonly Color32 Jasny = new Color32(234, 243, 222, 255);
        private static readonly Color32 Sekcja = new Color32(192, 221, 151, 255);
        private static readonly Color32 Przycisk = new Color32(99, 153, 34, 255);
        private static readonly Color32 PrzyciskNad = new Color32(151, 196, 89, 255);
        private static readonly Color32 Fiolet = new Color32(88, 101, 242, 255);

        private static void Zbuduj()
        {
            const float W = 560f, M = 18f;
            var widok = UIView.GetAView();
            var okno = widok.AddUIComponent(typeof(UIPanel)) as UIPanel;
            okno.name = "LimityBezGranic_OknoPowitania";
            okno.backgroundSprite = "GenericPanelWhite";
            okno.color = TloOkna;
            okno.width = W;
            okno.zOrder = 10000;

            var naglowek = okno.AddUIComponent<UIPanel>();
            naglowek.backgroundSprite = "GenericPanelWhite";
            naglowek.color = TloNaglowka;
            naglowek.size = new Vector2(W, 44f);
            naglowek.relativePosition = Vector3.zero;
            var uchwyt = okno.AddUIComponent<UIDragHandle>();
            uchwyt.target = okno;
            uchwyt.size = new Vector2(W, 44f);
            uchwyt.relativePosition = Vector3.zero;

            var tytul = okno.AddUIComponent<UILabel>();
            bool aktualizacja = Aktualizacja;
            tytul.text = aktualizacja ? Jezyk.T("aktualizacja_tytul", Wersja) : Jezyk.T("powitanie_tytul");
            tytul.textScale = 1.15f;
            tytul.textColor = Jasny;
            tytul.relativePosition = new Vector3(M, 13f);

            var znaczek = okno.AddUIComponent<UILabel>();
            znaczek.text = "NerdTV";
            znaczek.autoSize = false;
            znaczek.size = new Vector2(62f, 20f);
            znaczek.textAlignment = UIHorizontalAlignment.Center;
            znaczek.verticalAlignment = UIVerticalAlignment.Middle;
            znaczek.padding = new RectOffset(0, 0, 3, 0);
            znaczek.textScale = .75f;
            znaczek.backgroundSprite = "GenericPanelWhite";
            znaczek.color = Jasny;
            znaczek.textColor = new Color32(39, 80, 10, 255);
            znaczek.relativePosition = new Vector3(W - 62f - M, 12f);

            float y = 58f;
            if (aktualizacja)
            {
                foreach (var klucz in new[] { "aktualizacja_co", "zmiany" })
                {
                    var l = okno.AddUIComponent<UILabel>();
                    l.autoSize = false; l.wordWrap = true; l.autoHeight = true;
                    l.width = W - 2f * M;
                    l.textScale = klucz == "zmiany" ? .85f : .95f;
                    l.textColor = klucz == "zmiany" ? Jasny : Sekcja;
                    l.text = Jezyk.T(klucz);
                    l.relativePosition = new Vector3(M, y);
                    y += l.height + (klucz == "zmiany" ? 16f : 6f);
                }
                var linia = okno.AddUIComponent<UIPanel>();
                linia.backgroundSprite = "GenericPanelWhite";
                linia.color = TloNaglowka;
                linia.size = new Vector2(W - 2f * M, 2f);
                linia.relativePosition = new Vector3(M, y);
                y += 14f;
            }
            foreach (var klucz in new[] { "powitanie_1", "powitanie_2", "powitanie_3" })
            {
                var akapit = okno.AddUIComponent<UILabel>();
                akapit.autoSize = false;
                akapit.wordWrap = true;
                akapit.autoHeight = true;
                akapit.width = W - 2f * M;
                akapit.textScale = .85f;
                akapit.textColor = klucz == "powitanie_3" ? Sekcja : Jasny;
                akapit.text = Jezyk.T(klucz);
                akapit.relativePosition = new Vector3(M, y);
                y += akapit.height + 12f;
            }

            y += 6f;
            var stopka = okno.AddUIComponent<UIPanel>();
            stopka.backgroundSprite = "GenericPanelWhite";
            stopka.color = TloStopki;
            stopka.size = new Vector2(W, 54f);
            stopka.relativePosition = new Vector3(0f, y);

            var discord = Guzik(stopka, Jezyk.T("powitanie_discord"), Fiolet, new Color32(121, 131, 245, 255));
            discord.relativePosition = new Vector3(M, 12f);
            discord.eventClick += (c, e) => Application.OpenURL(Discord);

            // „Przypomnij później” – zamyka tylko na teraz; „Nie pokazuj więcej” – zapisuje znacznik.
            var pozniej = Guzik(stopka, Jezyk.T("powitanie_pozniej"), new Color32(51, 64, 47, 255), new Color32(73, 92, 67, 255));
            pozniej.relativePosition = new Vector3(Mathf.Round((W - pozniej.width) * .5f), 12f);
            pozniej.eventClick += (c, e) => Zamknij(okno, false);

            var ok = Guzik(stopka, Jezyk.T("powitanie_nie_pokazuj"), Przycisk, PrzyciskNad);
            ok.relativePosition = new Vector3(W - ok.width - M, 12f);
            ok.eventClick += (c, e) => Zamknij(okno);

            okno.height = y + 54f;
            okno.relativePosition = new Vector3(Mathf.Round((widok.fixedWidth - W) * .5f), Mathf.Round((widok.fixedHeight - okno.height) * .5f));
            okno.BringToFront();
            // Okno modalne: kliknięcia trafiają od razu do niego, nie do menu ani innych okien pod spodem.
            UIView.PushModal(okno);
            okno.Focus();
        }

        private static UIButton Guzik(UIComponent rodzic, string tekst, Color32 kolor, Color32 nad)
        {
            var b = rodzic.AddUIComponent<UIButton>();
            b.text = tekst;
            b.textScale = .9f;
            b.normalBgSprite = b.hoveredBgSprite = b.pressedBgSprite = b.focusedBgSprite = "GenericPanelWhite";
            b.color = kolor;
            b.hoveredColor = nad;
            b.pressedColor = nad;
            b.focusedColor = kolor;
            b.textColor = b.hoveredTextColor = b.pressedTextColor = b.focusedTextColor = Color.white;
            b.size = new Vector2(160f, 30f);
            b.textScale = .8f;
            b.textVerticalAlignment = UIVerticalAlignment.Middle;
            return b;
        }
    }
}
