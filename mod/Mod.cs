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
            Zgoda.PytajWMenu();
            HarmonyHelper.DoOnHarmonyReady(Latki.Zastosuj);
        }

        // Opcje moda: przełącznik pełnego trybu (łatka gry + podmiana DLL modów).
        public void OnSettingsUI(UIHelperBase helper)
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
            var grupa = helper.AddGroup(Jezyk.T("opcje_grupa"));
            string stan = Gra.Przerobiona ? Jezyk.T("stan_aktywny") : Zgoda.Udzielona ? Jezyk.T("stan_po_restarcie") : Jezyk.T("stan_wylaczony");
            grupa.AddCheckbox(Jezyk.T("opcje_pelny"), Zgoda.Udzielona, v => Zgoda.Udzielona = v);
            grupa.AddGroup(Jezyk.T("opcje_stan", stan));
        }

        public void OnDisabled()
        {
            Zgoda.Usun();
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
        }

        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario)
                return;
            Usun();
            obiekt = new GameObject("LimityBezGranic");
            obiekt.AddComponent<SkrotKlawiszowy>();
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
