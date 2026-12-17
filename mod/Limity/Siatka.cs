using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace LimityBezGranic
{
    // Budynki 49 152, odcinki 36 864, węzły 32 768, bloki stref 49 152 → 65 535 każde (ID ushort, tablice 65 536,
    // numer 65 535 zarezerwowany). Do tego przenumerowanie „uchwytów” RenderManagera, bo gra trzyma budynki,
    // odcinki, węzły i trasy wydarzeń w jednej przestrzeni numerów: 0 | 49 152 | 86 016 | 118 784.
    internal static class Siatka
    {
        // Bez łatki PatchLoadera numery są ushort → 65 536 (65 535 zarezerwowany). Z łatką (numery uint) → Gra.LimitPrzerobionej.
        internal static readonly uint Maks = Gra.Przerobiona ? Gra.LimitPrzerobionej : 65536u;
        internal const ushort Zapas = 65535;
        internal static readonly int Maski = (int)(Maks >> 6); // słowa po 64 bity
        private static readonly int LimitOstrzezenia = (int)Maks - 512; // odpowiednik 48 640 / 36 352 / 32 256 z gry
        private static readonly int Porcja = (int)(Maks >> 8); // obiektów na klatkę symulacji (256 klatek)
        // Ostatni numer losowany przez kamerę/komunikaty: bez łatki 65 534 (65 535 zarezerwowany), z łatką Maks − 1.
        private static readonly int OstatniLosowy = Gra.Przerobiona ? (int)Maks - 1 : 65534;

        internal const uint VanillaBudynki = 49152u, VanillaOdcinki = 36864u, VanillaWezly = 32768u, VanillaBloki = 49152u;

        // Znaczniki w m_modOverride: zapis zawiera powiększone tablice. Osobne dla każdego limitu, bo starsze
        // wersje moda zapisywały już ogólny klucz moda przy niezmienionych budynkach i sieciach.
        // Klucz zawiera rozmiar tablicy w zapisie: „… Budynki 65536” (bez łatki) albo „… Budynki 262144” (z łatką).
        internal static string Znacznik(string nazwa, uint rozmiar) => "User/Limity Bez Granic/" + nazwa + " " + rozmiar;
        private static readonly uint[] RozmiaryZapisu = { Gra.LimitPrzerobionej, 65536u };

        // Rozmiar tablicy w czytanym zapisie (wg znacznika) albo rozmiar z gry.
        private static uint RozmiarZapisu(string nazwa, uint vanilla)
        {
            foreach (uint r in RozmiaryZapisu)
                if (Latki.Znacznik(Znacznik(nazwa, r)))
                {
                    if (r > 65536u && !Gra.Przerobiona)
                        Log.Blad(nazwa + ": zapis ma " + r + " miejsc i numery 24-bitowe – do jego odczytu potrzebna jest łatka PatchLoadera (LimityBezGranic.Patch).");
                    return r;
                }
            if ((nazwa == "Odcinki" || nazwa == "Wezly") && WczytanoMnc) return RozmiarMnc;
            return vanilla;
        }

        // More Network Capacity / More Nodes/Segments (Workshop 3818403598): zapis z jego znacznikiem ma węzły i odcinki
        // w 65 024 miejscach, a prąd i woda – dane dla 65 024 węzłów (gra czyta tylko 32 768, więc strumień by się rozjechał).
        // Czytamy je w tych rozmiarach, żeby gracz mógł zastąpić tamten mod naszym. Przy zapisie znacznik usuwamy –
        // dalej miasto jest w formacie Limit Changera.
        internal const string ZnacznikMnc = "User/MoreNetworkCapacity/64K-v1";
        internal const uint RozmiarMnc = 65024u;
        internal static bool WczytanoMnc;   // ustawiane przed odczytem sieci; zostaje do końca wczytywania (Adaptive Networks)
        public static int WezlyPradWody() => WczytanoMnc ? (int)RozmiarMnc : (int)VanillaWezly;

        private static void PrzedPradem()
        {
            WczytanoMnc = Latki.Znacznik(ZnacznikMnc);
            if (!WczytanoMnc) return;
            var em = Singleton<ElectricityManager>.instance;
            if (em.m_nodeGroups.Length < (int)RozmiarMnc) em.m_nodeGroups = Tablice.Powieksz(em.m_nodeGroups, (int)RozmiarMnc, ushort.MaxValue);
        }

        private static void PrzedWoda()
        {
            WczytanoMnc = Latki.Znacznik(ZnacznikMnc);
            if (!WczytanoMnc) return;
            var wm = Singleton<WaterManager>.instance;
            if (wm.m_nodeData.Length < (int)RozmiarMnc) wm.m_nodeData = Tablice.Powieksz(wm.m_nodeData, (int)RozmiarMnc, default(WaterManager.Node));
        }

        // W Deserialize prądu i wody każde 32 768 to liczba węzłów – zamieniamy na rozmiar z czytanego zapisu.
        private static IEnumerable<CodeInstruction> WezlyMnc(IEnumerable<CodeInstruction> kod, MethodBase original)
        {
            var wolaj = AccessTools.Method(typeof(Siatka), nameof(WezlyPradWody));
            int ile = 0;
            foreach (var k in kod)
            {
                if ((k.opcode == OpCodes.Ldc_I4 || k.opcode == OpCodes.Ldc_I4_S) && k.operand is int v && v == (int)VanillaWezly)
                {
                    var nowa = new CodeInstruction(OpCodes.Call, wolaj);
                    nowa.labels.AddRange(k.labels); nowa.blocks.AddRange(k.blocks);
                    ile++;
                    yield return nowa;
                }
                else yield return k;
            }
            Log.Info("More Network Capacity: odczyt " + original.DeclaringType.Name + "." + original.Name + " – miejsc z liczbą węzłów: " + ile + ".");
        }

        private static void ZalozOdczytMnc()
        {
            if (Latki.TrybTestu) return;
            var tr = new HarmonyMethod(typeof(Siatka), nameof(WezlyMnc));
            Latki.Harmony.Patch(AccessTools.Method(typeof(ElectricityManager.Data), "Deserialize"),
                prefix: new HarmonyMethod(typeof(Siatka), nameof(PrzedPradem)), transpiler: tr);
            Latki.Harmony.Patch(AccessTools.Method(typeof(WaterManager.Data), "Deserialize"),
                prefix: new HarmonyMethod(typeof(Siatka), nameof(PrzedWoda)), transpiler: tr);
        }

        internal static bool Budynki, Odcinki, Wezly, Bloki;
        internal static bool Uchwyty => Budynki || Odcinki || Wezly;

        // Powody pozostawienia limitu na wartości gry – pokazywane w oknie Alt+L.
        internal static readonly List<string> Uwagi = new List<string>();

        // Nowy układ uchwytów RenderManagera.
        internal static readonly int UchwytOdcinki = (int)Maks, UchwytWezly = 2 * (int)Maks, UchwytTrasy = 3 * (int)Maks;
        internal static readonly int LiczbaUchwytow = UchwytTrasy + 258; // trasy wydarzeń 256 + 2 kolory specjalne
        private const int StaryUchwytOdcinki = 49152, StaryUchwytWezly = 86016, StaryUchwytTrasy = 118784, StaryUchwytTrasyWyscig = 119040;

        // Zestawy (DLL) modów, które mają własne tablice o rozmiarach z gry – wtedy limit zostaje na wartości gry.
        private static readonly string[] NiezgodneBudynki = { "TrafficManager" };
        private static readonly string[] NiezgodneOdcinki = { "TrafficManager" };
        // 81 Tiles 2 (EightyOne2) jest obsługiwany łatkami zgodności (Zgodnosc81Tiles), więc nie blokuje węzłów.
        private static readonly string[] NiezgodneWezly = { "TrafficManager", "NodeControllerRenewal", "StopsAndStations" };

        internal static void Zastosuj()
        {
            // Wybór gracza (Wybor): wyłączona grupa zostaje na limicie gry; odczyt powiększonych zapisów działa dalej,
            // a zapis wymagający wyłączonej grupy zatrzymuje Gra.PrzedWczytaniemPoziomu (komunikat zamiast awarii).
            Budynki = Wybor.Wlaczony("budynki") && Sprawdz("budynki", NiezgodneBudynki);
            if (!Wybor.Wlaczony("budynki")) Wybor.Uwaga("budynki");
            Odcinki = Wybor.Wlaczony("drogi") && Sprawdz("nazwa_odcinki_wezly", NiezgodneOdcinki);
            if (!Wybor.Wlaczony("drogi")) Wybor.Uwaga("drogi");
            // Odcinki i węzły idą razem: część metod (kolory, odświeżanie sieci) obsługuje oba naraz.
            Wezly = Odcinki && Sprawdz("wezly", NiezgodneWezly);
            if (!Wezly) Odcinki = false;
            Bloki = true;

            // Wczytywanie/zapis i rozmiary tablic – zawsze (zapis z powiększonymi tablicami trzeba umieć otworzyć).
            Latki.Zaloz(typeof(BuildingManager.Data), "Deserialize", typeof(Siatka), nameof(PrzedBudynkami), nameof(PoBudynkach));
            Latki.Zaloz(typeof(NetManager.Data), "Deserialize", typeof(Siatka), nameof(PrzedSiecia), nameof(PoSieci));
            Latki.Zaloz(typeof(ZoneManager.Data), "Deserialize", typeof(Siatka), nameof(PrzedBlokami), nameof(PoBlokach));
            Latki.Zaloz(typeof(LoadingManager), "LoadLevelComplete", typeof(Siatka), nameof(UstawZnaczniki), null);
            // 12.12 (vila): HundredTiles blokuje zapis miasta, gdy nieznany mod ma transpiler na ElectricityManager/
            // WaterManager.Data.Deserialize (jego własne łatki zapisu). HundredTiles ma własny odczyt More Network Capacity.
            if (Latki.WlaczonyZestaw("HundredTiles.Loader"))
            {
                Log.Info("HundredTiles: odczyt More Network Capacity zostawiony jemu.");
                if (Zgoda.Udzielona && !Gra.Przerobiona) { string u = Jezyk.T("uwaga_ht"); if (!Uwagi.Contains(u)) Uwagi.Add(u); }
            }
            else try { ZalozOdczytMnc(); } catch (Exception e) { Log.Blad("More Network Capacity (odczyt prądu/wody): " + e.Message); }
            if (Wezly)
            {
                Latki.Zaloz(typeof(ElectricityManager.Data), "Deserialize", typeof(Siatka), null, nameof(PoPradzie));
                Latki.Zaloz(typeof(WaterManager.Data), "Deserialize", typeof(Siatka), null, nameof(PoWodzie));
            }
            // Powiększenie tablic od razu przy tworzeniu menedżerów.
            foreach (var typ in new[] { typeof(BuildingManager), typeof(NetManager), typeof(ZoneManager), typeof(RenderManager),
                         typeof(CoverageManager), typeof(ElectricityManager), typeof(WaterManager), typeof(ToolController) })
                Latki.Zaloz(typ, "Awake", typeof(Siatka), null, nameof(PoAwake));

            if (Budynki) StaleBudynkow();
            if (Odcinki) StaleOdcinkow();
            if (Wezly) StaleWezlow();
            if (Bloki) StaleBlokow();
            if (Uchwyty) StaleUchwytow();
            // Pętle „for (ushort i…; i < m_size)” w edytorze assetów – tylko bez łatki (z łatką licznik jest uint).
            if ((Odcinki || Wezly) && !Gra.Przerobiona) ZalozOgraniczenieLicznikow();
            if (Wezly && Latki.WlaczonyZestaw("EightyOne2")) Zgodnosc81Tiles();

            if (!Latki.TrybTestu) PowiekszWszystko();
            Log.Info("Siatka: budynki " + Opis(Budynki) + ", odcinki " + Opis(Odcinki) + ", węzły " + Opis(Wezly) + ", bloki stref " + Opis(Bloki) + ".");
        }

        private static string Opis(bool aktywny) => aktywny ? (Gra.Przerobiona ? Maks.ToString("N0") : "65 535") : "jak w grze";

        private static bool Sprawdz(string nazwa, string[] zestawy)
        {
            // Pełny tryb: łatka przerabia WSZYSTKIE mody na nowe rozmiary (TM:PE, Node Controller, HideCrosswalks…). Zostawienie
            // tablic gry na starym rozmiarze psuło przerobione mody („Array index is out of range” w TM:PE CalculateCorners,
            // PrioritySignsTool, KianCommons NetUtil.ToSegment), więc w pełnym trybie nic nie blokuje limitu.
            if (Gra.Przerobiona) return true;
            foreach (string zestaw in zestawy)
                if (Latki.WlaczonyZestaw(zestaw))
                {
                    string uwaga = Jezyk.T("uwaga_mod", Jezyk.T(nazwa), zestaw);
                    if (!Uwagi.Contains(uwaga)) Uwagi.Add(uwaga);
                    Log.Info(uwaga);
                    return false;
                }
            return true;
        }

        // ---------- Stałe w metodach gry ----------

        private static void StaleBudynkow()
        {
            int m = (int)Maks;
            Latki.Zamien("BuildingManager.SimulationStepImpl", Gdzie.Mnozenie, 192, Porcja);
            Latki.Zamien("BuildingManager.UpdateColorMap", Gdzie.Wszedzie, 49152, m);
            Latki.Zamien("BuildingManager.UpdateBuildingColors", Gdzie.Wszedzie, 49151, m - 1);
            Latki.Zamien("BuildingManager.UpdateData", Gdzie.Porownanie, 49152, m);
            Latki.Zamien("BuildingManager.CheckLimits", Gdzie.Wszedzie, 48640, LimitOstrzezenia);
            foreach (string n in new[] { "CinematicCameraController.GetBuildingWithName", "CinematicCameraController.GetNearestBuilding",
                         "DecorationPropertiesPanel.ClearBuildings", "IceCreamStandAI.CheckAchievement", "BuildingDecoration.SavePaths" })
                Latki.Zamien(n, Gdzie.Porownanie, 49152, m);
            foreach (string n in new[] { "CinematicCameraController.GetRandomBuilding", "Cities.DemoMode.ScriptableDemo.GetRandomBuilding",
                         "MessageManager.GetRandomCitizenID", "MessageManager.GetRandomParkCitizenID", "MessageManager.GetRandomResidentID" })
                Latki.Zamien(n, Gdzie.Wszedzie, 49152, m, 49151, OstatniLosowy);
            Latki.Zamien("UnlockManager.FixMilestones", Gdzie.Porownanie, 49152, m);
            // (ID << 8) / 49152 – rozrzut faz animacji/dźwięku po numerze budynku; przy 65 536 daje dalej 0..255.
            foreach (string n in new[] { "CommonBuildingAI.CollapseBuilding", "CommonBuildingAI.PlayAudio", "CommonBuildingAI.RenderInstance",
                         "CommonBuildingAI.SimulationStep", "SolarPowerPlantAI.BuildingLoaded", "WaterCleanerAI.BuildingLoaded", "WindTurbineAI.BuildingLoaded" })
                Latki.Zamien(n, Gdzie.Wszedzie, 49152, m);
        }

        private static void StaleOdcinkow()
        {
            int m = (int)Maks;
            Latki.Zamien("NetManager.SimulationStepImpl", Gdzie.Mnozenie, 144, Porcja);
            Latki.Zamien("NetManager.LateUpdateData", Gdzie.Porownanie, 36864, m);
            Latki.Zamien("NetManager.UpdateData", Gdzie.Porownanie, 36864, m);
            Latki.Zamien("NetManager.OnLocaleChanged", Gdzie.Porownanie, 36864, m);
            Latki.Zamien("NetManager.UpdateColorMap", Gdzie.Wszedzie, 36864, m);
            Latki.Zamien("NetManager.UpdateSegmentColors", Gdzie.Wszedzie, 36863, m - 1);
            Latki.Zamien("NetManager.CheckLimits", Gdzie.Wszedzie, 36352, LimitOstrzezenia);
            foreach (string n in new[] { "BuildingDecoration.SavePaths", "BuildingDecoration.ClearDecorations", "CinematicCameraController.GetRoadWithName",
                         "CoverageManager.UpdateCoverage", "UnlockManager.FixMilestones",
                         "MaintenanceTruckAI.CheckTargetSegment", "SnowTruckAI.CheckTargetSegment", "WaterTruckAI.CheckTargetSegment" })
                Latki.Zamien(n, Gdzie.Porownanie, 36864, m);
            Latki.Zamien("CinematicCameraController.GetRandomRoad", Gdzie.Wszedzie, 36864, m, 36863, OstatniLosowy);
        }

        private static void StaleWezlow()
        {
            int m = (int)Maks;
            Latki.Zamien("NetManager.SimulationStepImpl", Gdzie.Mnozenie, 128, Porcja);
            Latki.Zamien("NetManager.UpdateData", Gdzie.Porownanie, 32768, m);
            Latki.Zamien("NetManager.UpdateColorMap", Gdzie.Wszedzie, 32768, m);
            Latki.Zamien("NetManager.UpdateNodeColors", Gdzie.Wszedzie, 32767, m - 1);
            Latki.Zamien("NetManager.CheckLimits", Gdzie.Wszedzie, 32256, LimitOstrzezenia);
            Latki.Zamien("CoverageManager.SetMode", Gdzie.Porownanie, 32768, m);
            Latki.Zamien("CoverageManager.UpdateCoverage", Gdzie.Porownanie, 32768, m);
            Latki.Zamien("BuildingDecoration.ClearDecorations", Gdzie.Porownanie, 32768, m);
            Latki.Zamien("BuildingDecoration.SavePaths", Gdzie.Porownanie, 32768, m);
            // Prąd i woda obsługują węzły w 128 porcjach po (32 768 >> 7) – tylko stała przed mnożeniem.
            Latki.Zamien("ElectricityManager.SimulationStepImpl", Gdzie.Mnozenie, 32768, m);
            Latki.Zamien("WaterManager.SimulationStepImpl", Gdzie.Mnozenie, 32768, m);
        }

        private static void StaleBlokow()
        {
            // Bloki stref symulowane w 1024 porcjach po 48 (= 49 152). Bez podmiany bloki o numerach ≥ 49 152
            // (strefy przy nowych drogach w dużym mieście) nigdy nie dostają SimulationStep → nic na nich nie rośnie.
            Latki.Zamien("ZoneManager.SimulationStepImpl", Gdzie.Mnozenie, 48, (int)(Maks >> 10));
            Latki.Zamien("ZoneManager.CheckLimits", Gdzie.Wszedzie, 48640, LimitOstrzezenia);
            Latki.Zamien("DistrictManager.SimulationStepImpl", Gdzie.Porownanie, 49152, (int)Maks);
        }

        // Przesunięcie uchwytów: odcinki 49 152 → 65 536, węzły 86 016 → 131 072, trasy 118 784 → 196 608.
        private static void StaleUchwytow()
        {
            int[] pary = { StaryUchwytOdcinki, UchwytOdcinki, StaryUchwytWezly, UchwytWezly, StaryUchwytTrasy, UchwytTrasy, StaryUchwytTrasyWyscig, UchwytTrasy + 256 };
            foreach (string m in new[] {
                         "NetManager.UpdateColorMap", "NetManager.UpdateSegmentRenderer", "NetManager.UpdateNodeRenderer", "NetManager.OnLocaleChanged",
                         "NetNode.PopulateGroupData", "NetNode.RefreshBendData", "NetNode.RefreshBendFenceData", "NetNode.RefreshEndData",
                         "NetNode.RefreshEndFenceData", "NetNode.RefreshJunctionData", "NetNode.RenderInstance",
                         "NetSegment.PopulateGroupData", "NetSegment.RayCast", "NetSegment.RefreshRoadFence", "NetSegment.RenderInstance",
                         "DefaultTool.RenderOverlay", "EventManager.UpdateColorMap", "EventManager.GetEventRouteRoadColorIndex" })
                // Każda z tych metod ma tylko część uchwytów, więc reguły są opcjonalne (błąd tylko przy zerze trafień).
                Latki.Zamien(m, Gdzie.Wszedzie, true, pary);
        }

        // ---------- Zgodność z 81 Tiles 2 ----------

        // 81 Tiles 2 zastępuje symulację prądu i wody własnymi wersjami, ale korzysta z tablic węzłów gry
        // (m_nodeGroups, m_nodeData), które tu i tak powiększamy. Do przerobienia są tylko jego stałe:
        // porcje węzłów na klatkę (32 768 >> 7) i kontrole „numer węzła >= 32 768” przy wczytywaniu impulsów.
        // Pętle zapisu (32 768 grup węzłów) zostają – format zapisu 81 Tiles się nie zmienia.
        private static void Zgodnosc81Tiles()
        {
            int m = (int)Maks;
            Latki.Zamien("EightyOne2.Patches.ExpandedElectricityManager.SimulationStepImpl", Gdzie.Mnozenie, 32768, m);
            Latki.Zamien("EightyOne2.Patches.ExpandedWaterManager.SimulationStepImpl", Gdzie.Mnozenie, 32768, m);
            Latki.Zamien("EightyOne2.Serialization.ElectricityDataContainer.Deserialize", Gdzie.PorownaniePola, 32768, m);
            Latki.Zamien("EightyOne2.Serialization.WaterDataContainer.ReadPulseGroups", Gdzie.PorownaniePola, 32768, m);
            Latki.Zamien("EightyOne2.Serialization.WaterDataContainer.ReadPulseUnits", Gdzie.PorownaniePola, 32768, m);
            Log.Info("Siatka: łatki zgodności dla 81 Tiles 2 (węzły 65 535 w jego symulacji prądu i wody).");
        }

        // ---------- Liczniki ushort ----------

        // Edytor assetów robi „for (ushort i = 0; i < m_nodes.m_size; i++)” – przy rozmiarze 65 536 pętla nigdy by się
        // nie skończyła. Po każdym odczycie Array16.m_size w tych metodach wstawiamy ograniczenie do 65 535.
        internal static readonly List<System.Reflection.MethodBase> MetodyLicznikow = new List<System.Reflection.MethodBase>();

        private static void ZalozOgraniczenieLicznikow()
        {
            // Lambdy w iteratorach siedzą w typach zagnieżdżonych kilka poziomów w głąb.
            var typy = new List<Type> { typeof(AssetEditorRoadUtils) };
            for (int n = 0; n < typy.Count; n++)
                typy.AddRange(typy[n].GetNestedTypes(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic));
            foreach (var typ in typy)
                foreach (var m in AccessTools.GetDeclaredMethods(typ))
                {
                    if (m.IsAbstract || m.IsGenericMethodDefinition) continue;
                    List<CodeInstruction> kod;
                    try
                    {
                        kod = PatchProcessor.GetOriginalInstructions(m);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (!kod.Exists(CzytaRozmiar)) continue;
                    MetodyLicznikow.Add(m);
                    if (!Latki.TrybTestu)
                        Latki.Harmony.Patch(m, transpiler: new HarmonyMethod(typeof(Siatka), nameof(TranspilerLicznikow)));
                }
            if (MetodyLicznikow.Count == 0) Log.Blad("Siatka: nie znaleziono pętli po m_size w edytorze assetów.");
        }

        private static bool CzytaRozmiar(CodeInstruction i) =>
            i.opcode == System.Reflection.Emit.OpCodes.Ldfld && i.operand is System.Reflection.FieldInfo f && f.Name == "m_size" &&
            f.DeclaringType != null && f.DeclaringType.IsGenericType && f.DeclaringType.GetGenericTypeDefinition() == typeof(Array16<>);

        internal static uint Ogranicz(uint rozmiar) => rozmiar > Zapas ? Zapas : rozmiar;

        internal static IEnumerable<CodeInstruction> TranspilerLicznikow(IEnumerable<CodeInstruction> instructions)
        {
            var ogranicz = AccessTools.Method(typeof(Siatka), nameof(Ogranicz));
            foreach (var i in instructions)
            {
                yield return i;
                if (CzytaRozmiar(i)) yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, ogranicz);
            }
        }

        // ---------- Rozmiary tablic ----------

        private static void PoAwake(object __instance)
        {
            try
            {
                Powieksz(__instance);
            }
            catch (Exception e)
            {
                Log.Blad("Powiększanie tablic w " + __instance?.GetType().Name + ": " + e);
            }
        }

        internal static void PowiekszWszystko()
        {
            if (Singleton<BuildingManager>.exists) Powieksz(Singleton<BuildingManager>.instance);
            if (Singleton<NetManager>.exists) Powieksz(Singleton<NetManager>.instance);
            if (Singleton<ZoneManager>.exists) Powieksz(Singleton<ZoneManager>.instance);
            if (Singleton<RenderManager>.exists) Powieksz(Singleton<RenderManager>.instance);
            if (Singleton<CoverageManager>.exists) Powieksz(Singleton<CoverageManager>.instance);
            if (Singleton<ElectricityManager>.exists) Powieksz(Singleton<ElectricityManager>.instance);
            if (Singleton<WaterManager>.exists) Powieksz(Singleton<WaterManager>.instance);
            var narzedzia = UnityEngine.Object.FindObjectOfType<ToolController>();
            if (narzedzia != null) Powieksz(narzedzia);
        }

        private static void Powieksz(object o)
        {
            switch (o)
            {
                case BuildingManager bm when Budynki:
                    PowiekszBudynki(bm);
                    break;
                case NetManager nm:
                    if (Odcinki) PowiekszOdcinki(nm);
                    if (Wezly) PowiekszWezly(nm);
                    break;
                case ZoneManager zm when Bloki:
                    PowiekszBloki(zm);
                    break;
                case RenderManager rm when Uchwyty:
                    PrzebudujUchwyty(rm);
                    break;
                case CoverageManager cm when Wezly:
                    Tablice.PowiekszPoleDowolne(cm, "m_nodes", (int)Maks); // ushort[] bez łatki, uint[] z łatką
                    Tablice.PowiekszPole<float>(cm, "m_distances", (int)Maks);
                    break;
                case ElectricityManager em when Wezly:
                    em.m_nodeGroups = Tablice.Powieksz(em.m_nodeGroups, (int)Maks, ushort.MaxValue);
                    break;
                case WaterManager wm when Wezly:
                    wm.m_nodeData = Tablice.Powieksz(wm.m_nodeData, (int)Maks, default(WaterManager.Node));
                    break;
                case ToolController tc:
                    if (Budynki)
                    {
                        Tablice.PowiekszPole<ulong>(tc, "m_collidingBuildings1", Maski);
                        Tablice.PowiekszPole<ulong>(tc, "m_collidingBuildings2", Maski);
                    }
                    if (Odcinki)
                    {
                        Tablice.PowiekszPole<ulong>(tc, "m_collidingSegments1", Maski);
                        Tablice.PowiekszPole<ulong>(tc, "m_collidingSegments2", Maski);
                    }
                    break;
            }
        }

        private static void PowiekszBudynki(BuildingManager bm)
        {
            bm.m_buildings = Tablice.Powieksz(bm.m_buildings, Maks, b => b.m_flags != Building.Flags.None);
            if (!Gra.Przerobiona) Tablice.Zarezerwuj(bm.m_buildings, Zapas);
            bm.m_updatedBuildings = Tablice.Powieksz(bm.m_updatedBuildings, Maski);
        }

        private static void PowiekszOdcinki(NetManager nm)
        {
            nm.m_segments = Tablice.Powieksz(nm.m_segments, Maks, s => s.m_flags != NetSegment.Flags.None);
            if (!Gra.Przerobiona) Tablice.Zarezerwuj(nm.m_segments, Zapas);
            nm.m_updatedSegments = Tablice.Powieksz(nm.m_updatedSegments, Maski);
            nm.m_adjustedSegments = Tablice.Powieksz(nm.m_adjustedSegments, Maski);
        }

        private static void PowiekszWezly(NetManager nm)
        {
            nm.m_nodes = Tablice.Powieksz(nm.m_nodes, Maks, n => n.m_flags != NetNode.Flags.None);
            if (!Gra.Przerobiona) Tablice.Zarezerwuj(nm.m_nodes, Zapas);
            nm.m_updatedNodes = Tablice.Powieksz(nm.m_updatedNodes, Maski);
        }

        private static void PowiekszBloki(ZoneManager zm)
        {
            zm.m_blocks = Tablice.Powieksz(zm.m_blocks, Maks, b => b.m_flags != 0);
            if (!Gra.Przerobiona) Tablice.Zarezerwuj(zm.m_blocks, Zapas);
            zm.m_updatedBlocks = Tablice.Powieksz(zm.m_updatedBlocks, Maski);
        }

        // Tekstura kolorów obiektów 512×256 → 512×512 i tablica uchwytów 119 042 → 196 866.
        private static void UstawRozmiarTekstury()
        {
            RenderManager.OBJECT_COLORMAP_WIDTH = FixedMath.GEqualPowerOf2(FixedMath.Sqrt(LiczbaUchwytow));
            RenderManager.OBJECT_COLORMAP_HEIGHT = FixedMath.GEqualPowerOf2(LiczbaUchwytow / RenderManager.OBJECT_COLORMAP_WIDTH);
            RenderManager.DefaultColorLocation = new Vector4(0.5f / RenderManager.OBJECT_COLORMAP_WIDTH, 0.5f / RenderManager.OBJECT_COLORMAP_HEIGHT, 0f, 0f);
        }

        private static void PrzebudujUchwyty(RenderManager rm)
        {
            if (rm.m_indices != null && rm.m_indices.Length >= LiczbaUchwytow) return;
            UstawRozmiarTekstury();
            // Stare numery uchwytów nic już nie znaczą – zwalniamy wszystkie przydzielone instancje.
            var indeksy = new ushort[LiczbaUchwytow];
            for (int i = 0; i < indeksy.Length; i++) indeksy[i] = ushort.MaxValue;
            if (rm.m_instances != null)
                for (int i = 0; i < rm.m_instances.Length; i++)
                {
                    rm.m_instances[i].m_holder = 0u;
                    rm.m_instances[i].m_instanceCount = 0;
                    rm.m_instances[i].m_lastUse = 0u;
                    rm.m_instances[i].m_nextInstance = ushort.MaxValue;
                    rm.m_instances[i].m_dirty = true;
                    rm.m_instances[i].m_initialized = false;
                }
            rm.m_indices = indeksy;
            rm.m_outOfInstances = false;
            var stara = rm.m_objectColorMap;
            var tekstura = new Texture2D(RenderManager.OBJECT_COLORMAP_WIDTH, RenderManager.OBJECT_COLORMAP_HEIGHT, TextureFormat.ARGB32, false, false)
            {
                filterMode = FilterMode.Point
            };
            var biale = new Color32[tekstura.width * tekstura.height];
            for (int i = 0; i < biale.Length; i++) biale[i] = new Color32(255, 255, 255, 255);
            tekstura.SetPixels32(biale);
            tekstura.Apply(false);
            rm.m_objectColorMap = tekstura;
            Shader.SetGlobalTexture("_ObjectColorMap", tekstura);
            if (stara != null) UnityEngine.Object.Destroy(stara);
            Log.Info("Siatka: tekstura kolorów " + tekstura.width + "×" + tekstura.height + ", uchwytów " + LiczbaUchwytow + ".");
        }

        // ---------- Wczytywanie ----------

        // Gra czyta z zapisu tyle wpisów, ile ma tablica – przed odczytem tablica musi mieć rozmiar z zapisu
        // (wg znacznika: 65 536, 262 144 albo rozmiar gry), a po odczycie powiększamy ją do limitu.
        private static uint zapisBudynki, zapisOdcinki, zapisWezly, zapisBloki;

        private static void PrzedBudynkami()
        {
            Gra.SprawdzZapis();
            var bm = Singleton<BuildingManager>.instance;
            zapisBudynki = RozmiarZapisu("Budynki", VanillaBudynki);
            if (bm.m_buildings.m_size != zapisBudynki) bm.m_buildings = new Array16<Building>(zapisBudynki);
            bm.m_updatedBuildings = Tablice.Powieksz(bm.m_updatedBuildings, (int)(zapisBudynki >> 6));
        }

        private static void PoBudynkach()
        {
            if (!Budynki && zapisBudynki <= VanillaBudynki) return;
            if (!Budynki) Log.Blad("Budynki: zapis ma " + zapisBudynki + " budynków, a limit jest wyłączony – tablice zostają powiększone, żeby nie stracić danych.");
            PowiekszBudynki(Singleton<BuildingManager>.instance);
        }

        private static void PrzedSiecia()
        {
            Gra.SprawdzZapis();
            var nm = Singleton<NetManager>.instance;
            WczytanoMnc = Latki.Znacznik(ZnacznikMnc);
            if (WczytanoMnc) Log.Info("More Network Capacity: zapis ze znacznikiem 64K – czytam sieć w rozmiarze " + RozmiarMnc + " i przenoszę do Limit Changera.");
            zapisOdcinki = RozmiarZapisu("Odcinki", VanillaOdcinki);
            zapisWezly = RozmiarZapisu("Wezly", VanillaWezly);
            if (nm.m_segments.m_size != zapisOdcinki) nm.m_segments = new Array16<NetSegment>(zapisOdcinki);
            if (nm.m_nodes.m_size != zapisWezly) nm.m_nodes = new Array16<NetNode>(zapisWezly);
            // 17.12 (Steam, m0ntesa): gra czyta tyle słów m_adjustedSegments, ile podaje zapis, bez sprawdzania długości tablicy.
            // More Nodes/Segments 5.1.10+ zapisuje ich 8192 (także bez swojego znacznika), my mamy 1024 albo 4096 –
            // „Array index is out of range”. Na czas odczytu dajemy zapas, w PoSieci wracamy do zwykłej długości.
            poprawioneDlugosc = nm.m_adjustedSegments.Length;
            nm.m_adjustedSegments = Tablice.Powieksz(nm.m_adjustedSegments, ZapasPoprawionych);
        }

        private const int ZapasPoprawionych = 65536;
        private static int poprawioneDlugosc;

        private static void PoSieci()
        {
            var nm = Singleton<NetManager>.instance;
            // Słowa ponad liczbę odcinków z zapisu są puste – skracamy, żeby nie trafiły do następnego zapisu.
            int slowa = Math.Max(poprawioneDlugosc, (int)(zapisOdcinki >> 6));
            if (slowa > 0 && nm.m_adjustedSegments.Length > slowa) Array.Resize(ref nm.m_adjustedSegments, slowa);
            if (Odcinki || zapisOdcinki > VanillaOdcinki) PowiekszOdcinki(nm);
            if (Wezly || zapisWezly > VanillaWezly) PowiekszWezly(nm);
            if ((zapisOdcinki > VanillaOdcinki && !Odcinki) || (zapisWezly > VanillaWezly && !Wezly))
                Log.Blad("Sieci: zapis ma powiększone odcinki/węzły, a limit jest wyłączony – tablice zostają powiększone, żeby nie stracić danych.");
        }

        private static void PrzedBlokami()
        {
            Gra.SprawdzZapis();
            var zm = Singleton<ZoneManager>.instance;
            zapisBloki = RozmiarZapisu("Bloki", VanillaBloki);
            if (zm.m_blocks.m_size != zapisBloki) zm.m_blocks = new Array16<ZoneBlock>(zapisBloki);
        }

        private static void PoBlokach()
        {
            if (Bloki || zapisBloki > VanillaBloki) PowiekszBloki(Singleton<ZoneManager>.instance);
        }

        // Prąd i woda zapisują tylko pierwsze 32 768 węzłów (format gry) – resztę zerujemy, symulacja ją odbuduje.
        private static void PoPradzie()
        {
            var g = Singleton<ElectricityManager>.instance.m_nodeGroups;
            for (int i = WezlyPradWody(); i < g.Length; i++) g[i] = ushort.MaxValue;
        }

        private static void PoWodzie()
        {
            var d = Singleton<WaterManager>.instance.m_nodeData;
            for (int i = WezlyPradWody(); i < d.Length; i++) d[i] = default(WaterManager.Node);
        }

        // Znaczniki zapisu odpowiadają faktycznym rozmiarom tablic (gra zapisuje pełną długość tablic).
        private static void UstawZnaczniki()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                UstawRozmiar(dane.m_modOverride, "Budynki", Singleton<BuildingManager>.instance.m_buildings.m_size, VanillaBudynki);
                UstawRozmiar(dane.m_modOverride, "Odcinki", Singleton<NetManager>.instance.m_segments.m_size, VanillaOdcinki);
                UstawRozmiar(dane.m_modOverride, "Wezly", Singleton<NetManager>.instance.m_nodes.m_size, VanillaWezly);
                UstawRozmiar(dane.m_modOverride, "Bloki", Singleton<ZoneManager>.instance.m_blocks.m_size, VanillaBloki);
                // Miasto z More Network Capacity zapisujemy już w formacie Limit Changera – jego znacznik nie może zostać.
                if (dane.m_modOverride.Remove(ZnacznikMnc)) Log.Info("More Network Capacity: znacznik usunięty – miasto zapisze się w formacie Limit Changera.");
            }
            Gra.UstawZnacznik24();
        }

        private static void UstawRozmiar(Dictionary<string, bool> slownik, string nazwa, uint rozmiar, uint vanilla)
        {
            foreach (uint r in RozmiaryZapisu) slownik.Remove(Znacznik(nazwa, r));
            if (rozmiar > vanilla) slownik[Znacznik(nazwa, rozmiar)] = true;
        }

        private static void Ustaw(Dictionary<string, bool> slownik, string klucz, bool wartosc)
        {
            if (wartosc) slownik[klucz] = true;
            else slownik.Remove(klucz);
        }
    }
}
