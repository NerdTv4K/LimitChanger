using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // Postacie w ruchu 65 536 → 262 144. Sam typ numeru (ushort → uint) zmienia łatka PatchLoadera
    // (LimityBezGranic.Patch.ipatch) jeszcze przed startem gry; tu tylko rozmiar tablicy przy wczytywaniu zapisu
    // (gra czyta tyle wpisów, ile ma tablica) i znacznik w zapisie.
    // Kod nie odwołuje się do CitizenManager.m_instances wprost – typ pola zależy od tego, czy łatka zadziałała.
    internal static class PostacieWRuchu
    {
        internal const uint Vanilla = 65536u, Limit = 262144u;
        internal const string Znacznik = "User/Limity Bez Granic/Postacie 262144";
        private static readonly FieldInfo pole = AccessTools.Field(typeof(CitizenManager), "m_instances");

        // Czy gra została przerobiona przez łatkę (pole jest Array32<CitizenInstance>).
        internal static bool Przerobione => pole != null && pole.FieldType == typeof(Array32<CitizenInstance>);
        internal static bool Aktywny;

        internal static void Zastosuj()
        {
            if (!Przerobione)
            {
                string uwaga = Jezyk.T("uwaga_pelny");
                if (!Siatka.Uwagi.Contains(uwaga)) Siatka.Uwagi.Add(uwaga);
                Log.Info(uwaga);
                return;
            }
            // Osobny przełącznik: zależy tylko od rozmiaru tej jednej tablicy (typ numeru i tak poszerza łatka).
            if (!Wybor.Wlaczony("postacie")) { Wybor.Uwaga("postacie"); return; }
            Aktywny = true;
            Latki.Zaloz(typeof(CitizenManager.Data), "Deserialize", typeof(PostacieWRuchu), nameof(PrzedWczytaniem), nameof(PoWczytaniu));
            Latki.Zaloz(typeof(LoadingManager), "LoadLevelComplete", typeof(PostacieWRuchu), nameof(UstawZnacznik), null);
            Log.Info("Postacie w ruchu: limit " + Limit + " (typ numeru poszerzony przez łatkę PatchLoadera).");
        }

        private static Array32<CitizenInstance> Tablica
        {
            get => (Array32<CitizenInstance>)pole.GetValue(Singleton<CitizenManager>.instance);
            set => pole.SetValue(Singleton<CitizenManager>.instance, value);
        }

        // Rozmiar tablicy (do okna Alt+L) – działa przy obu typach pola.
        internal static long Rozmiar()
        {
            var t = pole?.GetValue(Singleton<CitizenManager>.instance);
            return t == null ? 0 : Convert.ToInt64(Traverse.Create(t).Field("m_size").GetValue());
        }

        private static void PrzedWczytaniem()
        {
            uint rozmiar = Latki.Znacznik(Znacznik) ? Limit : Vanilla;
            if (Tablica.m_size != rozmiar) Tablica = new Array32<CitizenInstance>(rozmiar);
        }

        private static void PoWczytaniu()
        {
            Tablica = Tablice.Powieksz(Tablica, Limit, c => c.m_flags != CitizenInstance.Flags.None);
        }

        private static void UstawZnacznik()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                if (Tablica.m_size > Vanilla) dane.m_modOverride[Znacznik] = true;
                else dane.m_modOverride.Remove(Znacznik);
            }
        }
    }
}
