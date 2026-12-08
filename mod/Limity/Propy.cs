using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework;
using ColossalFramework.IO;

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
            if (!Wybor.Wlaczony("propy")) { Wybor.Uwaga("propy"); return; }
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
            try { WczytajEml(); }
            catch (Exception e) { Log.Blad("Propy: błąd odczytu danych Extended Managers Library: " + e); }
        }

        // ---- Zapisy z Extended Managers Library / Prop Anarchy (EML wyłączony, jego dane zostały w zapisie) ----
        internal const string KluczEml = "EManagers/PropAnarchy";
        internal static bool PrzejetoEml;

        private static void WczytajEml()
        {
            PrzejetoEml = false;
            var magazyn = Singleton<SimulationManager>.instance.m_serializableDataStorage;
            byte[] bajty;
            lock (magazyn)
            {
                if (!magazyn.TryGetValue(KluczEml, out bajty) || bajty == null) return;
                // Gra przenosi nieznane bloki danych do kolejnych zapisów – blok EML zostawał w zapisie na zawsze.
                // Usuwamy go: przy następnym zapisie propy są już w naszej tablicy.
                magazyn.Remove(KluczEml);
            }
            // Zapis zrobiony już przez Limit Changer (propy w naszej tablicy) – stary blok EML jest nieaktualny. Wczytanie go
            // ponownie nadpisywało prefaby propów starą tabelą EML (propy „rozrzucone” po mapie) i dublowało propy.
            if (zapis != Vanilla)
            {
                Log.Info("Propy: pominięto stary blok Extended Managers Library (zapis ma już propy Limit Changera) – usunięty z zapisu.");
                return;
            }
            DaneEml.Wynik = null;
            using (var strumien = new MemoryStream(bajty))
                DataSerializer.Deserialize<DaneEml>(strumien, DataSerializer.Mode.Memory, _ => typeof(DaneEml));
            var w = DaneEml.Wynik;
            if (w == null) return;

            var pm = Singleton<PropManager>.instance;
            PropInstance[] bufor = pm.m_props.m_buffer;
            var tryb = Singleton<SimulationManager>.instance.m_metaData.m_updateMode;
            bool edytor = tryb == SimulationManager.UpdateMode.NewAsset || tryb == SimulationManager.UpdateMode.LoadAsset;
            // Wysokość propów o stałej wysokości (EML zapisuje ją dla wszystkich propów).
            for (int i = 1; i < (int)Vanilla && i < w.Wysokosc.Length; i++)
                if (bufor[i].m_flags != 0 && (bufor[i].m_flags & 0x20) != 0 && w.MaWysokosc[i]) bufor[i].m_posY = w.Wysokosc[i];

            // Przez refleksję: w pełnym trybie numer propa jest uint (metoda prywatna, typ parametru zależy od trybu).
            var inicjuj = HarmonyLib.AccessTools.Method(typeof(PropManager), "InitializeProp");
            var typId = inicjuj.GetParameters()[0].ParameterType;
            var arg = new object[3];
            var zajete = new HashSet<uint>();
            int dodane = 0, utracone = 0, wolny = (int)Vanilla;
            for (int i = (int)Vanilla; i < w.Flagi.Length; i++)
            {
                if (w.Flagi[i] == 0) continue;
                int cel = i < bufor.Length && bufor[i].m_flags == 0 ? i : -1;
                if (cel < 0)
                {
                    while (wolny < bufor.Length && bufor[wolny].m_flags != 0) wolny++;
                    if (wolny >= bufor.Length) { utracone++; continue; }
                    cel = wolny;
                }
                bufor[cel] = default(PropInstance);
                bufor[cel].m_flags = w.Flagi[i];
                bufor[cel].m_infoIndex = w.Info[i];
                bufor[cel].m_posX = w.X[i];
                bufor[cel].m_posZ = w.Z[i];
                bufor[cel].m_angle = w.Kat[i];
                zajete.Add((uint)cel);
                arg[0] = typId == typeof(uint) ? (object)(uint)cel : (object)unchecked((ushort)cel);
                arg[1] = bufor[cel];
                arg[2] = edytor;
                inicjuj.Invoke(pm, arg);
                bufor[cel] = (PropInstance)arg[1];
                if ((bufor[cel].m_flags & 0x20) != 0 && w.MaWysokosc[i]) bufor[cel].m_posY = w.Wysokosc[i];
                dodane++;
            }
            if (zajete.Count > 0) UsunZWolnych(pm.m_props, zajete);
            PrzejetoEml = true;
            Log.Info("Propy: przejęto zapis Extended Managers Library – wczytano " + dodane + " propów ponad 65 536" +
                     (utracone > 0 ? ", NIE zmieściło się: " + utracone : "") + ".");
            if (utracone > 0) Siatka.Uwagi.Add(Jezyk.T("uwaga_propy_eml", utracone));
        }

        // Usuwa zajęte numery z listy wolnych miejsc tablicy (Array16/Array32 – przez refleksję), jednym przejściem.
        private static void UsunZWolnych(object tablica, HashSet<uint> numery)
        {
            var t = tablica.GetType();
            var fIle = HarmonyLib.AccessTools.Field(t, "m_unusedCount");
            var fWolne = HarmonyLib.AccessTools.Field(t, "m_unusedItems");
            int ile = (int)Convert.ToUInt32(fIle.GetValue(tablica));
            var wolne = (Array)fWolne.GetValue(tablica);
            int k = 0;
            for (int i = 0; i < ile; i++)
            {
                object v = wolne.GetValue(i);
                if (numery.Contains(Convert.ToUInt32(v))) continue;
                wolne.SetValue(v, k++);
            }
            fIle.SetValue(tablica, Convert.ChangeType((uint)k, fIle.FieldType));
        }

        // Format bloku "EManagers/PropAnarchy" (EML, wersje 1–4). Czytamy wszystko po kolei, zostawiamy to,
        // co obsługuje gra (flagi, prefab, pozycja, kąt, wysokość); skala/kolor/precyzyjna pozycja są pomijane.
        private sealed class DaneEml : IDataContainer
        {
            internal static DaneEml Wynik;
            internal ushort[] Flagi, Info, Kat, Wysokosc;
            internal short[] X, Z;
            internal bool[] MaWysokosc;

            public void Deserialize(DataSerializer s)
            {
                int n = s.ReadInt32();
                if (n <= (int)Vanilla || n > 16 * 1048576) return;
                PropInstance[] bufor = Singleton<PropManager>.instance.m_props.m_buffer;
                Flagi = new ushort[n]; Info = new ushort[n]; Kat = new ushort[n]; Wysokosc = new ushort[n];
                X = new short[n]; Z = new short[n]; MaWysokosc = new bool[n];
                int doV = Math.Min((int)Vanilla, bufor.Length);
                for (int i = 1; i < doV; i++) Flagi[i] = bufor[i].m_flags;

                var f = EncodedArray.UShort.BeginRead(s);
                for (int i = (int)Vanilla; i < n; i++) Flagi[i] = f.Read();
                f.EndRead();
                PrefabCollection<PropInfo>.BeginDeserialize(s);
                for (int i = 1; i < n; i++)
                    if (Flagi[i] != 0) Info[i] = (ushort)PrefabCollection<PropInfo>.Deserialize(true);
                PrefabCollection<PropInfo>.EndDeserialize(s);
                // EML przebudowuje tabelę prefabów propów od nowa – numery prefabów niżej 65 536 też bierzemy z niej.
                for (int i = 1; i < doV; i++) if (bufor[i].m_flags != 0) bufor[i].m_infoIndex = Info[i];
                var x = EncodedArray.Short.BeginRead(s);
                for (int i = (int)Vanilla; i < n; i++) if (Flagi[i] != 0) X[i] = x.Read();
                x.EndRead();
                var z = EncodedArray.Short.BeginRead(s);
                for (int i = (int)Vanilla; i < n; i++) if (Flagi[i] != 0) Z[i] = z.Read();
                z.EndRead();
                var k = EncodedArray.UShort.BeginRead(s);
                for (int i = (int)Vanilla; i < n; i++) if (Flagi[i] != 0) Kat[i] = k.Read();
                k.EndRead();
                var y = EncodedArray.UShort.BeginRead(s);
                for (int i = 1; i < n; i++)
                    if ((Flagi[i] & 0x20) != 0) { Wysokosc[i] = y.Read(); MaWysokosc[i] = true; }
                y.EndRead();
                // Precyzyjne X, Z, skala (po 1 liczbie) i kolor (4 liczby) – tylko do przeczytania.
                foreach (int ile in new[] { 1, 1, 1, 4 })
                {
                    var fl = EncodedArray.Float.BeginRead(s);
                    for (int i = 1; i < n; i++)
                        if (Flagi[i] != 0) for (int j = 0; j < ile; j++) fl.Read();
                    fl.EndRead();
                }
                Wynik = this;
            }

            public void Serialize(DataSerializer s) { }
            public void AfterDeserialize(DataSerializer s) { }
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
