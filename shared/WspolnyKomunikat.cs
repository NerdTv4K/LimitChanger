using ColossalFramework.UI;
using UnityEngine;

// WSPÓLNE okienko komunikatu modów NerdTV (zamiast szarego okna błędu gry ExceptionPanel).
// Ten sam plik jest wkompilowany w nasze mody – nie edytować kopii w modach osobno.
// Wygląd jak okno powitalne (WspolnePowitanie.cs): zielony nagłówek, znaczek NerdTV, ciemne tło, przycisk OK.
namespace NerdTVWspolne
{
    internal static class Komunikat
    {
        private static readonly Color32 TloOkna = new Color32(31, 42, 34, 255);
        private static readonly Color32 TloNaglowka = new Color32(59, 109, 17, 255);
        private static readonly Color32 TloStopki = new Color32(24, 33, 26, 255);
        private static readonly Color32 Jasny = new Color32(234, 243, 222, 255);
        private static readonly Color32 Przycisk = new Color32(99, 153, 34, 255);
        private static readonly Color32 PrzyciskNad = new Color32(151, 196, 89, 255);
        private const float W = 520f, M = 18f;

        // Pokazuje komunikat; gdy nie da się zbudować okna – zwykłe okno gry (gracz i tak dostaje informację).
        internal static void Pokaz(string tytul, string tekst)
        {
            try { Zbuduj(tytul, tekst); }
            catch (System.Exception e)
            {
                Debug.Log("[NerdTV] komunikat: " + e);
                try { UIView.library.ShowModal<ExceptionPanel>("ExceptionPanel").SetMessage(tytul, tekst, false); } catch { }
            }
        }

        private static void Zbuduj(string tytul, string tekst)
        {
            var widok = UIView.GetAView();
            var okno = widok.AddUIComponent(typeof(UIPanel)) as UIPanel;
            okno.name = "NerdTV_Komunikat";
            okno.backgroundSprite = "GenericPanelWhite";
            okno.color = TloOkna;
            okno.width = W;

            var naglowek = okno.AddUIComponent<UIPanel>();
            naglowek.backgroundSprite = "GenericPanelWhite";
            naglowek.color = TloNaglowka;
            naglowek.size = new Vector2(W, 44f);
            naglowek.relativePosition = Vector3.zero;
            var uchwyt = okno.AddUIComponent<UIDragHandle>();
            uchwyt.target = okno;
            uchwyt.size = new Vector2(W, 44f);
            uchwyt.relativePosition = Vector3.zero;

            var t = okno.AddUIComponent<UILabel>();
            t.text = tytul;
            t.textScale = 1.1f;
            t.textColor = Jasny;
            t.relativePosition = new Vector3(M, 13f);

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

            var l = okno.AddUIComponent<UILabel>();
            l.autoSize = false; l.wordWrap = true; l.autoHeight = true;
            l.width = W - 2f * M;
            l.textScale = .9f;
            l.textColor = Jasny;
            l.text = tekst;
            l.relativePosition = new Vector3(M, 58f);

            float yStopki = 58f + l.height + 16f;
            var stopka = okno.AddUIComponent<UIPanel>();
            stopka.backgroundSprite = "GenericPanelWhite";
            stopka.color = TloStopki;
            stopka.size = new Vector2(W, 54f);
            stopka.relativePosition = new Vector3(0f, yStopki);

            var ok = stopka.AddUIComponent<UIButton>();
            ok.text = "OK";
            ok.normalBgSprite = ok.hoveredBgSprite = ok.pressedBgSprite = ok.focusedBgSprite = "GenericPanelWhite";
            ok.color = Przycisk; ok.hoveredColor = PrzyciskNad; ok.pressedColor = PrzyciskNad; ok.focusedColor = Przycisk;
            ok.textColor = ok.hoveredTextColor = ok.pressedTextColor = ok.focusedTextColor = Color.white;
            ok.size = new Vector2(122f, 30f);
            ok.textVerticalAlignment = UIVerticalAlignment.Middle;
            ok.textHorizontalAlignment = UIHorizontalAlignment.Center;
            ok.textPadding = new RectOffset(0, 0, 4, 0);
            ok.textScale = .8f;
            ok.relativePosition = new Vector3(W - 122f - M, 12f);
            ok.eventClick += (c, e) => Zamknij(okno);
            okno.eventKeyDown += (c, e) =>
            {
                if (e.keycode == KeyCode.Escape || e.keycode == KeyCode.Return || e.keycode == KeyCode.KeypadEnter)
                { e.Use(); Zamknij(okno); }
            };

            okno.height = yStopki + 54f;
            okno.relativePosition = new Vector3(Mathf.Round((widok.fixedWidth - W) * .5f), Mathf.Round((widok.fixedHeight - okno.height) * .5f));
            okno.BringToFront();
            // Nad oknem błędu lub pytania gry nie przejmujemy sterowania – inaczej tamtego nie da się zamknąć.
            // Nad innym oknem modalnym (np. Opcje w menu głównym) MUSIMY: gra przyjmuje kliknięcia tylko w najwyższe
            // okno modalne, więc bez tego przycisk OK nie działał (GitHub Limit Changer #10).
            var modalne = UIView.GetModalComponent();
            if (modalne == null || (modalne.GetComponent<ExceptionPanel>() == null && modalne.GetComponent<ConfirmPanel>() == null))
            { UIView.PushModal(okno); okno.Focus(); }
        }

        private static void Zamknij(UIPanel okno)
        {
            try { if (okno != null && UIView.GetModalComponent() == okno) UIView.PopModal(); } catch { }
            if (okno != null) Object.Destroy(okno.gameObject);
        }
    }
}
