using System.Collections.Generic;
using ColossalFramework;

namespace LimityBezGranic
{
    // Propy 65 536 → 262 144 – tylko w pełnym trybie (łatka PatchLoadera poszerza numery propów ushort → uint;
    // bez niej numer propa ma 16 bitów, więc 65 536 to sufit). Format zapisu gry: zapis czyta tyle wpisów, ile ma
    // tablica, więc rozmiar tablicy w zapisie zapamiętuje znacznik „Propy 262144”.
    // Gdy włączony jest Extended Managers Library (własny menedżer propów), limit zostaje jemu.
    internal static class Propy
    {
        internal const uint Vanilla = 65536u;
        internal static readonly uint Maks = Gra.Przerobiona ? Gra.LimitPrzerobionej : Vanilla;
        private static readonly string Klucz = "User/Limity Bez Granic/Propy " + Gra.LimitPrzerobionej;

        internal static bool Aktywny;
        private static uint zapis = Vanilla;

        internal static void Zastosuj()
        {
            if (!Gra.Przerobiona) return; // bez łatki: informacja w uwadze o pełnym trybie
            if (Latki.WlaczonyZestaw("EManagersLib"))
            {
                string uwaga = Jezyk.T("uwaga_propy", "Extended Managers Library");
                if (!Siatka.Uwagi.Contains(uwaga)) Siatka.Uwagi.Add(uwaga);
                Log.Info(uwaga);
                return;
            }

            Latki.Zaloz(typeof(PropManager.Data), "Deserialize", typeof(Propy), nameof(PrzedWczytaniem), nameof(PoWczytaniu));
            Latki.Zaloz(typeof(PropManager), "Awake", typeof(Propy), null, nameof(Powieksz));
            Latki.Zaloz(typeof(LoadingManager), "LoadLevelComplete", typeof(Propy), nameof(UstawZnacznik), null);

            int m = (int)Maks;
            // Limit stawiania propów w grze (65 531) – w edytorze map zostaje 50 000.
            Latki.Zamien("PropManager.CheckLimits", Gdzie.Porownanie, 65531, m - 5);
            // Pętla po wszystkich propach.
            Latki.Zamien("PropManager.UpdateData", Gdzie.Porownanie, 65536, m);
            Latki.Zamien("BuildingDecoration.ClearDecorations", Gdzie.Porownanie, 65536, m);
            Latki.Zamien("BuildingDecoration.SaveProps", Gdzie.Porownanie, 65536, m);
            // Ograniczniki list w siatce propów („Invalid list detected”) – muszą przepuścić wszystkie propy.
            foreach (var n in new[] { "PropManager.EndRenderingImpl", "PropManager.SampleSmoothHeight", "PropManager.FinalizeProp",
                         "PropManager.UpdateProps", "PropManager.OverlapQuad", "PropManager.RayCast", "PropManager.TerrainUpdated",
                         "PropManager.AfterTerrainUpdate", "PropManager.CalculateGroupData", "PropManager.PopulateGroupData",
                         "PropTool.ApplyBrush", "DisasterHelpers.DestroyProps", "DistrictManager.MoveParkProps", "EventManager.UpdateProps" })
                Latki.Zamien(n, Gdzie.Porownanie, 65536, m);

            Aktywny = true;
            if (!Latki.TrybTestu && Singleton<PropManager>.exists) Powieksz();
            Log.Info("Propy: limit " + Maks + ".");
        }

        internal static void Powieksz()
        {
            var pm = Singleton<PropManager>.instance;
            pm.m_props = Tablice.Powieksz(pm.m_props, Maks, p => p.m_flags != 0);
            pm.m_updatedProps = Tablice.Powieksz(pm.m_updatedProps, (int)(Maks >> 6));
        }

        private static void PrzedWczytaniem()
        {
            var pm = Singleton<PropManager>.instance;
            zapis = Latki.Znacznik(Klucz) ? Gra.LimitPrzerobionej : Vanilla;
            if (pm.m_props.m_size != zapis) pm.m_props = new Array16<PropInstance>(zapis);
            pm.m_updatedProps = Tablice.Powieksz(pm.m_updatedProps, (int)(zapis >> 6));
        }

        private static void PoWczytaniu()
        {
            Powieksz();
        }

        private static void UstawZnacznik()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                if (Singleton<PropManager>.instance.m_props.m_size > Vanilla) dane.m_modOverride[Klucz] = true;
                else dane.m_modOverride.Remove(Klucz);
            }
        }
    }
}
