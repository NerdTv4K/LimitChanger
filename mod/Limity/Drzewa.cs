using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.IO;
using HarmonyLib;
using ICities;

namespace LimityBezGranic
{
    // Drzewa 262 144 → 2 097 152. Zapis zgodny z Unlimited Trees (klucz "mabako/unlimiter", format 3):
    // pierwsze 262 144 drzew idzie w zwykłym zapisie gry, reszta w osobnym bloku danych.
    internal static class Drzewa
    {
        internal const uint Maks = 2097152u;
        internal const int Vanilla = 262144;
        internal const string KluczDanych = "mabako/unlimiter";

        internal static bool Aktywny;
        private delegate void Inicjuj(TreeManager tm, uint drzewo, ref TreeInstance dane, bool edytorAssetow);
        private static Inicjuj inicjujDrzewo;

        // Metody gry, w których 262 144 jest ogranicznikiem pętli po siatce drzew.
        private static readonly string[] metody =
        {
            "BuildingDecoration.ClearDecorations", "BuildingDecoration.SaveProps", "CommonBuildingAI.HandleFireSpread",
            "DisasterHelpers.DestroyTrees", "DistrictManager.MoveParkTrees", "FireCopterAI.FindBurningTree",
            "ForestFireAI.FindClosestTree", "NaturalResourceManager.TreesModified", "TreeManager.AfterTerrainUpdate",
            "TreeManager.CalculateAreaHeight", "TreeManager.CalculateGroupData", "TreeManager.EndRenderingImpl",
            "TreeManager.FinalizeTree", "TreeManager.HandleFireSpread", "TreeManager.OverlapQuad",
            "TreeManager.PopulateGroupData", "TreeManager.RayCast", "TreeManager.SampleSmoothHeight",
            "TreeManager.TerrainUpdated", "TreeManager.UpdateData", "TreeManager.UpdateTrees",
            "TreeTool.ApplyBrush", "WeatherManager.FindStrikeTarget",
        };

        // Nazwa innego moda, któremu zostawiono limit drzew (null = limit podnosi Limit Changer).
        internal static string ObcyMod;

        internal static void Zastosuj()
        {
            // Inne mody od limitu drzew łatają te same metody – dwie łatki naraz psują renderowanie drzew.
            // 12.12 (vila): HundredTiles zapisuje drzewa po swojemu (pozycje poza mapą 25 kafli) w łatkach na
            // TreeManager.Data – nasze podmieniające prefiksy wyłączały jego zapis i blokowały zapis miasta.
            foreach (string zestaw in new[] { "TreeControl", "TreeUnlimiter", "HundredTiles.Loader" })
                if (Latki.WlaczonyZestaw(zestaw))
                {
                    ObcyMod = zestaw == "TreeUnlimiter" ? "Unlimited Trees" : zestaw == "TreeControl" ? "Tree Control" : "HundredTiles";
                    string uwaga = Jezyk.T("uwaga_drzewa", ObcyMod);
                    if (!Siatka.Uwagi.Contains(uwaga)) Siatka.Uwagi.Add(uwaga);
                    Log.Info(uwaga);
                    return;
                }
            if (Latki.WlaczonyMod("Unlimited Trees Mod"))
            {
                ObcyMod = "Unlimited Trees";
                Log.Info("Drzewa: włączony jest Unlimited Trees – zostawiam ten limit jemu.");
                return;
            }
            if (!Wybor.Wlaczony("drzewa")) { Wybor.Uwaga("drzewa"); return; }
            inicjujDrzewo = (Inicjuj)Delegate.CreateDelegate(typeof(Inicjuj), null, AccessTools.Method(typeof(TreeManager), "InitializeTree"));
            Latki.Zaloz(typeof(TreeManager.Data), "Deserialize", typeof(Drzewa), nameof(Wczytaj), null);
            Latki.Zaloz(typeof(TreeManager.Data), "Serialize", typeof(Drzewa), nameof(Zapisz), null);
            // Po nazwie: przy kilku przeciążeniach wystarczy, że stała jest w którymkolwiek (bez fałszywych błędów w logu).
            foreach (string nazwa in metody)
                Latki.Zamien(nazwa, Gdzie.Porownanie, Vanilla, (int)Maks);
            Latki.ZamienStale(Latki.Metoda(typeof(TreeManager), "CheckLimits"), 250000, (int)Maks - 12144, 262139, (int)Maks - 5);
            Aktywny = true;
            Log.Info("Drzewa: limit 2 097 152.");
        }

        internal static void Powieksz()
        {
            var tm = Singleton<TreeManager>.instance;
            tm.m_trees = Tablice.Powieksz(tm.m_trees, Maks, d => d.m_flags != 0);
            tm.m_updatedTrees = Tablice.Powieksz(tm.m_updatedTrees, (int)(Maks >> 6));
        }

        // Pełne wczytanie drzew: zwykły zapis gry (262 144) + dodatkowy blok.
        private static bool Wczytaj(DataSerializer s)
        {
            var profiler = Singleton<LoadingManager>.instance.m_loadingProfilerSimulation;
            profiler.BeginDeserialize(s, "TreeManager");
            Powieksz();
            var tm = Singleton<TreeManager>.instance;
            TreeInstance[] bufor = tm.m_trees.m_buffer;
            uint[] siatka = tm.m_treeGrid;
            tm.m_trees.ClearUnused();
            tm.m_burningTrees.Clear();
            var tryb = Singleton<SimulationManager>.instance.m_metaData.m_updateMode;
            bool edytorAssetow = tryb == SimulationManager.UpdateMode.NewAsset || tryb == SimulationManager.UpdateMode.LoadAsset;
            for (int i = 0; i < siatka.Length; i++) siatka[i] = 0u;
            for (int i = Vanilla; i < bufor.Length; i++) bufor[i] = default(TreeInstance);

            var flagi = EncodedArray.UShort.BeginRead(s);
            for (int i = 1; i < Vanilla; i++)
                bufor[i].m_flags = (ushort)(flagi.Read() & ~(int)(TreeInstance.Flags.FireDamage | TreeInstance.Flags.Burning));
            flagi.EndRead();
            PrefabCollection<TreeInfo>.BeginDeserialize(s);
            for (int i = 1; i < Vanilla; i++)
                if (bufor[i].m_flags != 0) bufor[i].m_infoIndex = (ushort)PrefabCollection<TreeInfo>.Deserialize(true);
            PrefabCollection<TreeInfo>.EndDeserialize(s);
            var x = EncodedArray.Short.BeginRead(s);
            for (int i = 1; i < Vanilla; i++) bufor[i].m_posX = bufor[i].m_flags != 0 ? x.Read() : (short)0;
            x.EndRead();
            var z = EncodedArray.Short.BeginRead(s);
            for (int i = 1; i < Vanilla; i++) bufor[i].m_posZ = bufor[i].m_flags != 0 ? z.Read() : (short)0;
            z.EndRead();
            if (s.version >= 266)
            {
                int ile = (int)s.ReadUInt24();
                tm.m_burningTrees.EnsureCapacity(ile);
                for (int n = 0; n < ile; n++)
                {
                    TreeManager.BurningTree palace = default(TreeManager.BurningTree);
                    palace.m_treeIndex = s.ReadUInt24();
                    palace.m_fireIntensity = (byte)s.ReadUInt8();
                    palace.m_fireDamage = (byte)s.ReadUInt8();
                    if (palace.m_treeIndex == 0 || palace.m_treeIndex >= Vanilla) continue;
                    tm.m_burningTrees.Add(palace);
                    bufor[palace.m_treeIndex].m_flags |= 64;
                    if (palace.m_fireIntensity != 0) bufor[palace.m_treeIndex].m_flags |= 128;
                }
            }

            int dodatkowe = WczytajDodatkowe(bufor);

            for (uint i = (uint)bufor.Length - 1; i >= 1; i--)
            {
                bufor[i].m_nextGridTree = 0u;
                bufor[i].m_posY = 0;
                if (bufor[i].m_flags == 0) tm.m_trees.ReleaseItem(i);
            }
            for (uint i = 1; i < bufor.Length; i++)
            {
                if (bufor[i].m_flags == 0) continue;
                inicjujDrzewo(tm, i, ref bufor[i], edytorAssetow);
            }
            if (dodatkowe > 0) Log.Info("Drzewa: wczytano " + dodatkowe + " drzew ponad limit gry.");
            profiler.EndDeserialize(s, "TreeManager");
            return false;
        }

        // ---- Zapisy z Tree Control (blok "MoreTrees") – Tree Control wyłączony, jego drzewa zostały w zapisie ----
        internal const string KluczTreeControl = "MoreTrees";
        internal static bool PrzejetoTreeControl;

        private sealed class DaneTreeControl : IDataContainer
        {
            internal static TreeInstance[] Bufor;
            internal static int Wczytane, Utracone;

            public void Deserialize(DataSerializer s)
            {
                if (s.ReadInt32() > 0) return; // nieznana wersja formatu
                int n = s.ReadInt32();
                if (n <= Vanilla || n > 16 * 1048576) return;
                TreeInstance[] b = Bufor;
                var flagi = new ushort[n];
                var f = EncodedArray.UShort.BeginRead(s);
                for (int i = Vanilla; i < n; i++)
                    flagi[i] = (ushort)(f.Read() & ~(int)(TreeInstance.Flags.FireDamage | TreeInstance.Flags.Burning));
                f.EndRead();
                var info = new ushort[n];
                PrefabCollection<TreeInfo>.BeginDeserialize(s, true);
                for (int i = Vanilla; i < n; i++) if (flagi[i] != 0) info[i] = (ushort)PrefabCollection<TreeInfo>.Deserialize(true);
                PrefabCollection<TreeInfo>.EndDeserialize(s, true);
                var x = EncodedArray.Short.BeginRead(s);
                var px = new short[n];
                for (int i = Vanilla; i < n; i++) if (flagi[i] != 0) px[i] = x.Read();
                x.EndRead();
                var z = EncodedArray.Short.BeginRead(s);
                for (int i = Vanilla; i < n; i++)
                {
                    if (flagi[i] == 0) continue;
                    short pz = z.Read();
                    if (i >= b.Length) { Utracone++; continue; }
                    b[i].m_flags = flagi[i];
                    b[i].m_infoIndex = info[i];
                    b[i].m_posX = px[i];
                    b[i].m_posZ = pz;
                    Wczytane++;
                }
                z.EndRead();
                // Płonące drzewa – pomijamy (gaszone przy wczytaniu, jak w zwykłym zapisie powyżej limitu).
            }

            public void Serialize(DataSerializer s) { }
            public void AfterDeserialize(DataSerializer s) { }
        }

        private static int WczytajTreeControl(TreeInstance[] bufor, byte[] bajty)
        {
            DaneTreeControl.Bufor = bufor;
            DaneTreeControl.Wczytane = DaneTreeControl.Utracone = 0;
            using (var strumien = new System.IO.MemoryStream(bajty))
                DataSerializer.Deserialize<DaneTreeControl>(strumien, DataSerializer.Mode.Memory, _ => typeof(DaneTreeControl));
            DaneTreeControl.Bufor = null;
            PrzejetoTreeControl = true;
            Log.Info("Drzewa: przejęto zapis Tree Control – " + DaneTreeControl.Wczytane + " drzew ponad limit gry" +
                     (DaneTreeControl.Utracone > 0 ? ", NIE zmieściło się: " + DaneTreeControl.Utracone : "") + ".");
            return DaneTreeControl.Wczytane;
        }

        // Blok dodatkowych drzew w formacie Unlimited Trees (wersje 1–3) albo Tree Control ("MoreTrees").
        private static int WczytajDodatkowe(TreeInstance[] bufor)
        {
            var magazyn = Singleton<SimulationManager>.instance.m_serializableDataStorage;
            byte[] bajty;
            PrzejetoTreeControl = false;
            lock (magazyn)
                if (magazyn.TryGetValue(KluczTreeControl, out bajty) && bajty != null) { }
                else bajty = null;
            if (bajty != null)
            {
                try { return WczytajTreeControl(bufor, bajty); }
                catch (Exception e) { Log.Blad("Drzewa: błąd odczytu danych Tree Control: " + e); }
            }
            lock (magazyn)
                if (!magazyn.TryGetValue(KluczDanych, out bajty)) return 0;
            if (bajty == null || bajty.Length < 2 || bajty.Length % 2 != 0) return 0;
            var dane = new ushort[bajty.Length / 2];
            Buffer.BlockCopy(bajty, 0, dane, 0, bajty.Length);
            ushort wersja = dane[0];
            int poz, koniec = bufor.Length;
            bool spakowane = false;
            int liczbaSpakowanych = 0;
            if (wersja == 1) { poz = 1; koniec = Math.Min(1048576, bufor.Length); }
            else if (wersja == 2 || wersja == 3)
            {
                poz = wersja == 3 ? 10 : 3;
                int zapisany = (dane[1] << 16) | dane[2];
                if (zapisany <= 0 || zapisany > 2097152) return 0;
                koniec = Math.Min(zapisany, bufor.Length);
                if (wersja == 3)
                {
                    liczbaSpakowanych = (dane[3] << 16) | dane[4];
                    spakowane = (dane[9] & 1) != 0;
                }
            }
            else
            {
                Log.Blad("Drzewa: nieznany format dodatkowych drzew (" + wersja + ").");
                return 0;
            }
            int wczytane = 0;
            int ile = spakowane ? Math.Min(liczbaSpakowanych, bufor.Length - Vanilla) : koniec - Vanilla;
            for (int n = 0, i = Vanilla; n < ile && poz < dane.Length; n++, i++)
            {
                ushort f = (ushort)(dane[poz++] & ~(int)(TreeInstance.Flags.FireDamage | TreeInstance.Flags.Burning));
                bufor[i].m_flags = f;
                if (f == 0) continue;
                if (poz + 3 > dane.Length) { bufor[i].m_flags = 0; break; }
                bufor[i].m_infoIndex = dane[poz++];
                bufor[i].m_posX = (short)dane[poz++];
                bufor[i].m_posZ = (short)dane[poz++];
                wczytane++;
            }
            return wczytane;
        }

        // Zapis zgodny z grą: tylko pierwsze 262 144 drzew w zwykłym zapisie (resztę dopisuje Dane.OnSaveData).
        private static bool Zapisz(DataSerializer s)
        {
            var profiler = Singleton<LoadingManager>.instance.m_loadingProfilerSimulation;
            profiler.BeginSerialize(s, "TreeManager");
            var tm = Singleton<TreeManager>.instance;
            TreeInstance[] bufor = tm.m_trees.m_buffer;
            int num = Math.Min(bufor.Length, Vanilla);
            var flagi = EncodedArray.UShort.BeginWrite(s);
            for (int i = 1; i < num; i++) flagi.Write(bufor[i].m_flags);
            flagi.EndWrite();
            try
            {
                PrefabCollection<TreeInfo>.BeginSerialize(s);
                for (int i = 1; i < num; i++)
                    if (bufor[i].m_flags != 0) PrefabCollection<TreeInfo>.Serialize(bufor[i].m_infoIndex);
            }
            finally
            {
                PrefabCollection<TreeInfo>.EndSerialize(s);
            }
            var x = EncodedArray.Short.BeginWrite(s);
            for (int i = 1; i < num; i++) if (bufor[i].m_flags != 0) x.Write(bufor[i].m_posX);
            x.EndWrite();
            var z = EncodedArray.Short.BeginWrite(s);
            for (int i = 1; i < num; i++) if (bufor[i].m_flags != 0) z.Write(bufor[i].m_posZ);
            z.EndWrite();
            var palace = new List<TreeManager.BurningTree>();
            for (int i = 0; i < tm.m_burningTrees.m_size; i++)
                if (tm.m_burningTrees.m_buffer[i].m_treeIndex < Vanilla) palace.Add(tm.m_burningTrees.m_buffer[i]);
            s.WriteUInt24((uint)palace.Count);
            foreach (var p in palace)
            {
                s.WriteUInt24(p.m_treeIndex);
                s.WriteUInt8(p.m_fireIntensity);
                s.WriteUInt8(p.m_fireDamage);
            }
            profiler.EndSerialize(s, "TreeManager");
            return false;
        }

        // Dodatkowe drzewa (od 262 144) – spakowane, format 3 Unlimited Trees.
        internal static void ZapiszDodatkowe()
        {
            var tm = Singleton<TreeManager>.instance;
            TreeInstance[] bufor = tm.m_trees.m_buffer;
            var lista = new List<ushort>(1024) { 3, (ushort)(Maks >> 16), (ushort)(Maks & 0xFFFF), 0, 0, 0, 0, 0, 0, 1 };
            int ile = 0;
            for (int i = Vanilla; i < bufor.Length; i++)
            {
                if (bufor[i].m_flags == 0) continue;
                lista.Add(bufor[i].m_flags);
                lista.Add(bufor[i].m_infoIndex);
                lista.Add((ushort)bufor[i].m_posX);
                lista.Add((ushort)bufor[i].m_posZ);
                ile++;
            }
            var magazyn = Singleton<SimulationManager>.instance.m_serializableDataStorage;
            lock (magazyn)
            {
                if (ile == 0)
                {
                    magazyn.Remove(KluczDanych);
                    return;
                }
                lista[3] = (ushort)(ile >> 16);
                lista[4] = (ushort)(ile & 0xFFFF);
                var bajty = new byte[lista.Count * 2];
                for (int i = 0; i < lista.Count; i++)
                {
                    bajty[i * 2] = (byte)(lista[i] & 0xFF);
                    bajty[i * 2 + 1] = (byte)(lista[i] >> 8);
                }
                magazyn[KluczDanych] = bajty;
            }
            Log.Info("Drzewa: zapisano " + ile + " drzew ponad limit gry.");
        }
    }

    // Zapis dodatkowych danych moda przed zapisem miasta.
    public sealed class Dane : SerializableDataExtensionBase
    {
        public override void OnSaveData()
        {
            try
            {
                if (Drzewa.Aktywny) Drzewa.ZapiszDodatkowe();
                // Dane przejęte od wyłączonych modów zapisuje teraz Limit Changer – stary blok usuwamy, żeby po
                // ponownym włączeniu tamtego moda nie wczytał nieaktualnych danych.
                var magazyn = Singleton<SimulationManager>.instance.m_serializableDataStorage;
                lock (magazyn)
                {
                    if (Drzewa.Aktywny && Drzewa.PrzejetoTreeControl) magazyn.Remove(Drzewa.KluczTreeControl);
                    if (Propy.Aktywny && Propy.PrzejetoEml) magazyn.Remove(Propy.KluczEml);
                }
            }
            catch (Exception e)
            {
                Log.Blad("Błąd zapisu dodatkowych danych: " + e);
            }
        }
    }
}
