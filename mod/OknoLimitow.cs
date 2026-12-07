using System;
using System.Collections.Generic;
using System.Globalization;
using ColossalFramework.UI;
using UnityEngine;

namespace LimityBezGranic
{
    // Okno z podglądem wszystkich limitów, w stylu paneli informacyjnych Cities: Skylines.
    public sealed class OknoLimitow : UIPanel
    {
        private const float Szerokosc = 480f;
        private const float WysokoscNaglowka = 44f;
        private const float WysokoscWiersza = 48f;
        private const float WysokoscSekcji = 30f;
        private const float Margines = 16f;

        // Wspólny styl okien modów NerdTV – zielony „miejski”.
        private static readonly Color32 Zielony = new Color32(151, 196, 89, 255);    // #97c459 pasek
        private static readonly Color32 Zolty = new Color32(239, 159, 39, 255);      // #ef9f27 ostrzeżenie
        private static readonly Color32 Czerwony = new Color32(226, 75, 74, 255);    // #e24b4a krytyczne
        private static readonly Color32 KolorSekcji = new Color32(192, 221, 151, 255); // #c0dd97
        private static readonly Color32 KolorOpisu = new Color32(234, 243, 222, 255);  // #eaf3de
        private static readonly Color32 TloOkna = new Color32(31, 42, 34, 255);       // #1f2a22
        private static readonly Color32 TloNaglowka = new Color32(59, 109, 17, 255);  // #3b6d11
        private static readonly Color32 TloStopki = new Color32(24, 33, 26, 255);     // #18211a
        private static readonly Color32 TekstZnaczka = new Color32(39, 80, 10, 255);  // #27500a
        private const float WysokoscStopki = 24f;

        private static OknoLimitow okno;
        private static Vector3? zapamietanaPozycja;

        private sealed class Wiersz
        {
            public Func<long> Zajete, Maksimum;
            public long Gra; // limit w niezmienionej grze
            public UILabel Wartosc, Porownanie;
            public UIProgressBar Pasek;
        }

        private readonly List<Wiersz> wiersze = new List<Wiersz>();
        private float nastepneOdswiezenie;
        private static readonly NumberFormatInfo Liczby = new NumberFormatInfo { NumberGroupSeparator = " ", NumberDecimalDigits = 0 };

        internal static void Przelacz()
        {
            if (okno == null)
            {
                okno = (OknoLimitow)UIView.GetAView().AddUIComponent(typeof(OknoLimitow));
                return;
            }
            okno.isVisible = !okno.isVisible;
            if (okno.isVisible) okno.Odswiez();
        }

        internal static void Zamknij()
        {
            if (okno == null) return;
            zapamietanaPozycja = okno.relativePosition;
            UnityEngine.Object.Destroy(okno.gameObject);
            okno = null;
        }

        public override void Start()
        {
            base.Start();
            name = "LimityBezGranic_Okno";
            backgroundSprite = "GenericPanelWhite";
            color = TloOkna;
            width = Szerokosc;
            canFocus = true;
            isInteractive = true;

            var naglowek = AddUIComponent<UIPanel>();
            naglowek.backgroundSprite = "GenericPanelWhite";
            naglowek.color = TloNaglowka;
            naglowek.size = new Vector2(Szerokosc, WysokoscNaglowka);
            naglowek.relativePosition = Vector3.zero;

            var tytul = AddUIComponent<UILabel>();
            tytul.text = Jezyk.T("okno_tytul");
            tytul.textScale = 1.15f;
            tytul.textColor = KolorOpisu;
            tytul.relativePosition = new Vector3(Margines, 13f);

            var znaczek = AddUIComponent<UILabel>();
            znaczek.text = "NerdTV";
            znaczek.textScale = .75f;
            znaczek.textColor = TekstZnaczka;
            znaczek.backgroundSprite = "GenericPanelWhite";
            znaczek.color = KolorOpisu;
            znaczek.autoSize = false;
            znaczek.size = new Vector2(62f, 20f);
            znaczek.textAlignment = UIHorizontalAlignment.Center;
            znaczek.verticalAlignment = UIVerticalAlignment.Middle;
            znaczek.padding = new RectOffset(0, 0, 3, 0);
            znaczek.relativePosition = new Vector3(Szerokosc - 112f, 14f);

            var uchwyt = AddUIComponent<UIDragHandle>();
            uchwyt.target = this;
            uchwyt.relativePosition = Vector3.zero;
            uchwyt.size = new Vector2(Szerokosc - 44f, WysokoscNaglowka);

            var zamknij = AddUIComponent<UIButton>();
            zamknij.normalBgSprite = "buttonclose";
            zamknij.hoveredBgSprite = "buttonclosehover";
            zamknij.pressedBgSprite = "buttonclosepressed";
            zamknij.size = new Vector2(32f, 32f);
            zamknij.relativePosition = new Vector3(Szerokosc - 40f, 6f);
            zamknij.eventClick += (c, e) => isVisible = false;

            float y = WysokoscNaglowka + 4f;
            y = Sekcja(Jezyk.T("sekcja_mieszkancy"), y);
            y = Dodaj(Jezyk.T("mieszkancy"), 1048576, () => CitizenManager.instance.m_citizenCount, () => CitizenManager.instance.m_citizens.m_size, y);
            y = Dodaj(Jezyk.T("jednostki"), 524288, () => CitizenManager.instance.m_unitCount, () => CitizenManager.instance.m_units.m_size, y);
            y = Dodaj(Jezyk.T("postacie"), 65536, () => CitizenManager.instance.m_instanceCount, PostacieWRuchu.Rozmiar, y);

            y = Sekcja(Jezyk.T("sekcja_ruch"), y);
            y = Dodaj(Jezyk.T("pojazdy"), 16384, () => VehicleManager.instance.m_vehicleCount, () => VehicleManager.instance.m_vehicles.m_size, y);
            y = Dodaj(Jezyk.T("zaparkowane"), 32768, () => VehicleManager.instance.m_parkedCount, () => VehicleManager.instance.m_parkedVehicles.m_size, y);
            y = Dodaj(Jezyk.T("linie"), 256, () => TransportManager.instance.m_lineCount, () => TransportManager.instance.m_lines.m_size, y);
            y = Dodaj(Jezyk.T("sciezki"), 262144, () => PathManager.instance.m_pathUnitCount, () => PathManager.instance.m_pathUnits.m_size, y);

            y = Sekcja(Jezyk.T("sekcja_zabudowa"), y);
            y = Dodaj(Jezyk.T("budynki"), 49152, () => BuildingManager.instance.m_buildingCount, () => BuildingManager.instance.m_buildings.m_size, y);
            y = Dodaj(Jezyk.T("odcinki"), 36864, () => NetManager.instance.m_segmentCount, () => NetManager.instance.m_segments.m_size, y);
            y = Dodaj(Jezyk.T("wezly"), 32768, () => NetManager.instance.m_nodeCount, () => NetManager.instance.m_nodes.m_size, y);
            y = Dodaj(Jezyk.T("pasy"), 262144, () => NetManager.instance.m_laneCount, () => NetManager.instance.m_lanes.m_size, y);
            y = Dodaj(Jezyk.T("bloki"), 49152, () => ZoneManager.instance.m_blockCount, () => ZoneManager.instance.m_blocks.m_size, y);

            y = Sekcja(Jezyk.T("sekcja_przyroda"), y);
            y = Dodaj(Jezyk.T("drzewa"), 262144, () => TreeManager.instance.m_treeCount, () => TreeManager.instance.m_trees.m_size, y);
            y = Dodaj(Jezyk.T("propy"), 65536, () => PropManager.instance.m_propCount, () => PropManager.instance.m_props.m_size, y);

            // Limity zostawione na wartości gry (niezgodne mody) – krótka informacja pod listą.
            var uwagi = new List<string>(Siatka.Uwagi);
            // Inny mod przejął limit drzew, ale go nie podniósł – powiedz graczowi, co zrobić.
            if (Drzewa.ObcyMod != null && TreeManager.exists && TreeManager.instance.m_trees.m_size <= 262144)
                uwagi.Insert(0, Jezyk.T("uwaga_drzewa_stoi", Drzewa.ObcyMod, TreeManager.instance.m_trees.m_size.ToString("#,0", Liczby)));
            foreach (string uwaga in uwagi)
            {
                var opis = AddUIComponent<UILabel>();
                opis.autoSize = false;
                opis.wordWrap = true;
                opis.autoHeight = true;
                opis.width = Szerokosc - 2f * Margines;
                opis.textScale = .75f;
                opis.textColor = Zolty;
                opis.text = uwaga;
                opis.relativePosition = new Vector3(Margines, y + 4f);
                y += opis.height + 6f;
            }

            y += 8f;
            var stopka = AddUIComponent<UIPanel>();
            stopka.backgroundSprite = "GenericPanelWhite";
            stopka.color = TloStopki;
            stopka.size = new Vector2(Szerokosc, WysokoscStopki);
            stopka.relativePosition = new Vector3(0f, y);
            var wersja = stopka.AddUIComponent<UILabel>();
            wersja.text = "Limit Changer v" + typeof(OknoLimitow).Assembly.GetName().Version.ToString(3) + " · Alt+L · NerdTV";
            wersja.textScale = .7f;
            wersja.textColor = KolorSekcji;
            wersja.relativePosition = new Vector3(Margines, 6f);
            height = y + WysokoscStopki;
            var widok = GetUIView();
            relativePosition = zapamietanaPozycja ?? new Vector3(Mathf.Round((widok.fixedWidth - width) * .5f), 110f);
            Odswiez();
        }

        private float Sekcja(string nazwa, float y)
        {
            var etykieta = AddUIComponent<UILabel>();
            etykieta.text = nazwa.ToUpperInvariant();
            etykieta.textScale = .8f;
            etykieta.textColor = KolorSekcji;
            etykieta.relativePosition = new Vector3(Margines, y + 10f);
            return y + WysokoscSekcji;
        }

        private float Dodaj(string nazwa, long gra, Func<long> zajete, Func<long> maksimum, float y)
        {
            var opis = AddUIComponent<UILabel>();
            opis.text = nazwa;
            opis.textScale = .85f;
            opis.textColor = KolorOpisu;
            opis.relativePosition = new Vector3(Margines, y);

            var wartosc = AddUIComponent<UILabel>();
            wartosc.autoSize = false;
            wartosc.textAlignment = UIHorizontalAlignment.Right;
            wartosc.textScale = .85f;
            wartosc.size = new Vector2(190f, 18f);
            wartosc.relativePosition = new Vector3(Szerokosc - Margines - 190f, y);

            var pasek = AddUIComponent<UIProgressBar>();
            pasek.backgroundSprite = "LevelBarBackground";
            pasek.progressSprite = "LevelBarForeground";
            pasek.size = new Vector2(Szerokosc - 2f * Margines, 8f);
            pasek.relativePosition = new Vector3(Margines, y + 20f);
            pasek.minValue = 0f;
            pasek.maxValue = 1f;

            // Druga linia: limit w niezmienionej grze i krotność.
            var porownanie = AddUIComponent<UILabel>();
            porownanie.autoSize = false;
            porownanie.textAlignment = UIHorizontalAlignment.Right;
            porownanie.textScale = .7f;
            porownanie.size = new Vector2(Szerokosc - 2f * Margines, 14f);
            porownanie.relativePosition = new Vector3(Margines, y + 31f);

            wiersze.Add(new Wiersz { Zajete = zajete, Maksimum = maksimum, Gra = gra, Wartosc = wartosc, Porownanie = porownanie, Pasek = pasek });
            return y + WysokoscWiersza;
        }

        public override void Update()
        {
            base.Update();
            if (!isVisible || Time.realtimeSinceStartup < nastepneOdswiezenie) return;
            Odswiez();
        }

        private void Odswiez()
        {
            nastepneOdswiezenie = Time.realtimeSinceStartup + .5f;
            foreach (var w in wiersze)
            {
                long zajete, maks;
                try
                {
                    zajete = w.Zajete();
                    maks = w.Maksimum();
                }
                catch (Exception)
                {
                    w.Wartosc.text = "—";
                    continue;
                }
                float udzial = maks > 0 ? Mathf.Clamp01(zajete / (float)maks) : 0f;
                w.Wartosc.text = zajete.ToString("#,0", Liczby) + " / " + maks.ToString("#,0", Liczby);
                w.Pasek.value = udzial;
                w.Pasek.progressColor = udzial >= .9f ? Czerwony : udzial >= .7f ? Zolty : Zielony;
                w.Wartosc.textColor = udzial >= .9f ? (Color32)Czerwony : (Color32)Color.white;
                if (maks > w.Gra)
                {
                    double krotnosc = maks / (double)w.Gra;
                    string k = krotnosc >= 10 ? krotnosc.ToString("0", CultureInfo.InvariantCulture) : krotnosc.ToString("0.#", CultureInfo.InvariantCulture);
                    w.Porownanie.text = Jezyk.T("limit_gry", w.Gra.ToString("#,0", Liczby), k);
                    w.Porownanie.textColor = Zielony;
                }
                else
                {
                    w.Porownanie.text = Jezyk.T("limit_gry_bez", w.Gra.ToString("#,0", Liczby));
                    w.Porownanie.textColor = KolorSekcji;
                }
            }
        }
    }
}
