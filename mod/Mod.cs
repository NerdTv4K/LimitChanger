using CitiesHarmony.API;
using ICities;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("TestyLimitow")]

namespace LimityBezGranic
{
    public sealed class Mod : IUserMod
    {
        public string Name => "Limit Changer";

        public string Description => Jezyk.T("opis_moda");

        public void OnEnabled()
        {
            Debug.Log("[Limity Bez Granic] Włączono moda. Pełny tryb: " + (Gra.Przerobiona ? "aktywny" : Zgoda.Udzielona ? "włączony, aktywny po ponownym uruchomieniu" : "wyłączony"));
#if TEST
            Test36.Utworz();
#endif
            JezykGry.Pilnuj();
            Powitanie.PokazWMenu();
            Zgoda.PytajWMenu();
            HarmonyHelper.DoOnHarmonyReady(() =>
            {
                try { ErrorWindowLog.Apply(); } catch (System.Exception e) { Log.Blad("Error window log: " + e.Message); }
                Latki.Zastosuj();
                try { ZgodnoscKian.Zastosuj(); } catch (System.Exception e) { Log.Blad("KianCommons: " + e.Message); }
                try { ZgodnoscAr.Zastosuj(); } catch (System.Exception e) { Log.Blad("Adaptive Roads: " + e.Message); }
                try { ZgodnoscImt.Zastosuj(); } catch (System.Exception e) { Log.Blad("IMT: " + e.Message); }
            });
        }

        // Opcje moda: przełącznik pełnego trybu (łatka gry + podmiana DLL modów).
        public void OnSettingsUI(UIHelperBase helper)
        {
            try { OpcjeNerdTV(helper); return; }
            catch (System.Exception e) { Log.Blad("opcje NerdTV – zwykłe opcje gry: " + e); }
            OpcjeGry(helper);
        }

        // Strona opcji w zielonym stylu NerdTV (_ModWspolne\WspolneOpcje.cs), układ liczony ręcznie.
        private static void OpcjeNerdTV(UIHelperBase helper)
        {
            var s = new NerdTVWspolne.StronaOpcji(helper);
            s.Grupa("Limit Changer");
            var opcjeJezyka = (string[])Jezyk.Nazwy.Clone();
            opcjeJezyka[0] = Jezyk.T("opcje_jezyk_auto");
            s.Wybor(Jezyk.T("opcje_jezyk"), opcjeJezyka, System.Math.Max(0, System.Array.IndexOf(Jezyk.Kody, Jezyk.Wybrany)), i =>
            {
                Jezyk.Wybrany = Jezyk.Kody[i];
                OknoLimitow.Zamknij(); // okno zbuduje się na nowo w nowym języku
            });
            s.Opis(Jezyk.T("opcje_okno"), false);

            s.Grupa(Jezyk.T("opcje_grupa"));
            string stan = Gra.Przerobiona ? Jezyk.T("stan_aktywny") : Zgoda.Udzielona ? Jezyk.T("stan_po_restarcie") : Jezyk.T("stan_wylaczony");
            s.Checkbox(Jezyk.T("opcje_pelny"), Zgoda.Udzielona, v => Zgoda.Udzielona = v);
            s.Opis(Jezyk.T("opcje_stan", stan));

            // Które limity podnosić (Wybor) – zmiana od następnego uruchomienia gry.
            s.Grupa(Jezyk.T("wybor_grupa"));
            foreach (var klucz in Wybor.Klucze)
            {
                string k = klucz;
                if (Wybor.Zablokowany(k))
                {
                    // Pełny tryb: limit zawsze podniesiony – widoczny, zaznaczony, bez możliwości zmiany.
                    s.Checkbox(Jezyk.T("wybor_" + k) + " (" + Jezyk.T("wybor_zawsze") + ")", true, v => { }, true);
                    s.Opis(Jezyk.T("wybor_" + k + "_opis"));
                    continue;
                }
                s.Checkbox(Jezyk.T("wybor_" + k), Wybor.Zapisany(k), v => Wybor.Ustaw(k, v));
                s.Opis(Jezyk.T("wybor_" + k + "_opis"));
            }
            if (Gra.Przerobiona) s.Opis(Jezyk.T("wybor_zablokowane"), false);
            s.Opis(Jezyk.T("wybor_opis"), false);

            // Ta sama informacja co w oknie powitalnym – zawsze widoczna w opcjach moda.
            s.Grupa(Jezyk.T("powitanie_tytul"));
            foreach (var klucz in new[] { "powitanie_1", "powitanie_2", "powitanie_3" })
                s.Tekst(Jezyk.T(klucz), klucz == "powitanie_3");
            s.Przycisk("Discord – https://discord.gg/WgwxpsVKrb", () => Application.OpenURL("https://discord.gg/WgwxpsVKrb"));
            s.Zakoncz();
        }

        // Zapasowe zwykłe opcje gry – gdy strona NerdTV się nie zbuduje.
        private static void OpcjeGry(UIHelperBase helper)
        {
            var ogolne = helper.AddGroup("Limit Changer");
            var opcjeJezyka = (string[])Jezyk.Nazwy.Clone();
            opcjeJezyka[0] = Jezyk.T("opcje_jezyk_auto");
            ogolne.AddDropdown(Jezyk.T("opcje_jezyk"), opcjeJezyka, System.Math.Max(0, System.Array.IndexOf(Jezyk.Kody, Jezyk.Wybrany)), i =>
            {
                Jezyk.Wybrany = Jezyk.Kody[i];
                OknoLimitow.Zamknij(); // okno zbuduje się na nowo w nowym języku
            });
            ogolne.AddGroup(Jezyk.T("opcje_okno"));
            // Ta sama informacja co w oknie powitalnym – zawsze widoczna w opcjach moda.
            try
            {
                var info = helper.AddGroup(Jezyk.T("powitanie_tytul")) as UIHelper;
                var panel = info?.self as ColossalFramework.UI.UIPanel;
                if (panel != null)
                    foreach (var klucz in new[] { "powitanie_1", "powitanie_2", "powitanie_3" })
                    {
                        var l = panel.AddUIComponent<ColossalFramework.UI.UILabel>();
                        l.autoSize = false;
                        l.wordWrap = true;
                        l.autoHeight = true;
                        l.width = 680f;
                        l.textScale = .85f;
                        l.textColor = klucz == "powitanie_3" ? new Color32(192, 221, 151, 255) : new Color32(234, 243, 222, 255);
                        l.text = Jezyk.T(klucz);
                    }
                info?.AddButton("Discord – https://discord.gg/WgwxpsVKrb", () => Application.OpenURL("https://discord.gg/WgwxpsVKrb"));
            }
            catch { }
            var grupa = helper.AddGroup(Jezyk.T("opcje_grupa"));
            string stan = Gra.Przerobiona ? Jezyk.T("stan_aktywny") : Zgoda.Udzielona ? Jezyk.T("stan_po_restarcie") : Jezyk.T("stan_wylaczony");
            grupa.AddCheckbox(Jezyk.T("opcje_pelny"), Zgoda.Udzielona, v => Zgoda.Udzielona = v);
            grupa.AddGroup(Jezyk.T("opcje_stan", stan));
            var wybor = helper.AddGroup(Jezyk.T("wybor_grupa"));
            foreach (var klucz in Wybor.Klucze)
            {
                if (Wybor.Zablokowany(klucz)) continue;
                string k = klucz;
                wybor.AddCheckbox(Jezyk.T("wybor_" + k), Wybor.Zapisany(k), v => Wybor.Ustaw(k, v));
            }
            if (Gra.Przerobiona) wybor.AddGroup(Jezyk.T("wybor_zablokowane"));
            wybor.AddGroup(Jezyk.T("wybor_opis"));
        }

        public void OnDisabled()
        {
            Zgoda.Usun();
            Powitanie.Usun();
            // Wyłączenie/odinstalowanie moda: oryginalne DLL innych modów wracają od razu (łatka i tak przerobi je przy
            // następnym starcie, jeśli mod jest włączony i pełny tryb zostaje).
            try { Zgoda.PrzywrocOryginaly(); } catch { }
            Ladowanie.Usun();
            if (HarmonyHelper.IsHarmonyInstalled) Latki.Cofnij();
        }
    }

    public sealed class Ladowanie : LoadingExtensionBase
    {
        private static GameObject obiekt;

        public override void OnCreated(ILoading loading)
        {
            Latki.PowiekszTablice();
            ZgodnoscTmpe.Dopasuj();
            try { ZgodnoscTmpeZapis.Zastosuj(); } catch (System.Exception e) { Log.Blad("TM:PE zapis: " + e.Message); }
            try { ZgodnoscNs.Zastosuj(); } catch (System.Exception e) { Log.Blad("Network Skins: " + e.Message); }
            try { ZgodnoscChirper.Zastosuj(); } catch (System.Exception e) { Log.Blad("Chirper: " + e.Message); }
            try { ZgodnoscAn.Zastosuj(); } catch (System.Exception e) { Log.Blad("Adaptive Networks: " + e.Message); }
            try { ZgodnoscTlm.Zastosuj(); } catch (System.Exception e) { Log.Blad("Transport Lines Manager: " + e.Message); }
            try { ZgodnoscPropControl.Zastosuj(); } catch (System.Exception e) { Log.Blad("Prop Control: " + e.Message); }
            try { ZgodnoscPropPainter.Zastosuj(); } catch (System.Exception e) { Log.Blad("Prop Painter: " + e.Message); }
            try { ZgodnoscPrzystanki.Zastosuj(); } catch (System.Exception e) { Log.Blad("Stops and Stations: " + e.Message); }
            try { PomiarZaciec.Zastosuj(); } catch (System.Exception e) { Log.Blad("Pomiar zacięć: " + e.Message); }
            try { ZgodnoscFreeFill.Zastosuj(); } catch (System.Exception e) { Log.Blad("FreeFill: " + e.Message); }
            try { ZgodnoscTcr.Zastosuj(); } catch (System.Exception e) { Log.Blad("Traffic Congestion Report: " + e.Message); }
            try { ZgodnoscLightAndShade.Zastosuj(); } catch (System.Exception e) { Log.Blad("Light and Shade: " + e.Message); }
            try { ZgodnoscRealTime.Zastosuj(); } catch (System.Exception e) { Log.Blad("Real Time: " + e.Message); }
            try { ZgodnoscKian.Zastosuj(); } catch (System.Exception e) { Log.Blad("KianCommons: " + e.Message); }
            try { ZgodnoscAr.Zastosuj(); } catch (System.Exception e) { Log.Blad("Adaptive Roads: " + e.Message); }
            try { Linie.ZgodnoscModow(); } catch (System.Exception e) { Log.Blad("Linie transportu – zgodność modów: " + e.Message); }
            try { ZgodnoscZoningAdjuster.Dopasuj(); } catch (System.Exception e) { Log.Blad("Zoning Adjuster: " + e.Message); }
            try { ZgodnoscCalmCity.Dopasuj(); } catch (System.Exception e) { Log.Blad("Calm City Simulation: " + e.Message); }
        }

        public override void OnLevelLoaded(LoadMode mode)
        {
            ZgodnoscTmpe.PoWczytaniu();
            PomiarZaciec.NoweMiasto();
            if (mode == LoadMode.LoadGame)
                try { ZgodnoscPropPainter.PoWczytaniu(); } catch (System.Exception e) { Log.Blad("Prop Painter: " + e.Message); }
            try { ZgodnoscZoningAdjuster.Dopasuj(); } catch (System.Exception e) { Log.Blad("Zoning Adjuster: " + e.Message); }
            try { ZgodnoscCalmCity.Dopasuj(); } catch (System.Exception e) { Log.Blad("Calm City Simulation: " + e.Message); }
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario)
                return;
            Usun();
            obiekt = new GameObject("LimityBezGranic");
            obiekt.AddComponent<SkrotKlawiszowy>();
#if TEST
            if (System.Environment.GetEnvironmentVariable("LBG_FREEFILL") != null) obiekt.AddComponent<ZgodnoscFreeFill.Proba>();
#endif
        }

        public override void OnLevelUnloading()
        {
            Usun();
        }

        internal static void Usun()
        {
            OknoLimitow.Zamknij();
            if (obiekt != null) Object.Destroy(obiekt);
            obiekt = null;
        }
    }

    // Alt+L otwiera i zamyka okno limitów.
    public sealed class SkrotKlawiszowy : MonoBehaviour
    {
        private void Update()
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);
            if (alt && Input.GetKeyDown(KeyCode.L))
                OknoLimitow.Przelacz();
        }
    }
}
