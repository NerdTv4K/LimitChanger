using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Math;
using HarmonyLib;
using UnityEngine;

namespace LimityBezGranic
{
    // Linie transportu publicznego 256 → 512, tylko w pełnym trybie.
    // Gra ma na sztywno 256: tablica linii i jej dane do rysowania (TransportManager.Awake), maska ulong[4] zmienionych
    // linii oraz pętle „< 256” (rysowanie, usuwanie linii, wybieranie myszą, osiągnięcia, UpdateData, panel linii,
    // narzędzie linii, statystyka turystów). Numer linii to ushort, więc 512 mieści się bez przeróbki typów.
    // Zapis: gra zapisuje pełną długość tablicy, dlatego rozmiar trzymamy w znaczniku "User/Limity Bez Granic/Linie 512"
    // i przed odczytem ustawiamy tablicę na rozmiar z zapisu (jak przy innych limitach).
    internal static class Linie
    {
        internal const uint Vanilla = 256u, Maks = 512u;
        private const string Nazwa = "Linie";
        internal static bool Aktywny;
        private static uint wczytany;

        internal static void Zastosuj()
        {
            if (!Gra.Przerobiona && !Latki.TrybTestu) return; // tryb podstawowy: limit gry bez zmian
            if (!Wybor.Wlaczony("linie")) { Wybor.Uwaga("linie"); return; }
            // More Transport Lines sam podnosi ten limit i zapisuje rozmiar we własnym formacie – zostawiamy go jemu.
            if (Latki.WlaczonyMod("More Transport Lines"))
            {
                string uwaga = Jezyk.T("uwaga_mod", Jezyk.T("linie"), "More Transport Lines");
                if (!Siatka.Uwagi.Contains(uwaga)) Siatka.Uwagi.Add(uwaga);
                Log.Info("Linie transportu: włączony jest More Transport Lines – zostawiam ten limit jemu.");
                return;
            }
            Aktywny = true;
            int m = (int)Maks;
            // Blokada budowy nowej linii: gra pozwala na 251 (5 miejsc zapasu) – u nas Maks − 5.
            Latki.Zamien("TransportManager.CheckLimits", Gdzie.Porownanie, 251, m - 5);
            // Tylko ograniczniki pętli – inne 256 w tych metodach (np. kolory) zostają.
            foreach (var metoda in new[]
            {
                "TransportManager.RenderLines", "TransportManager.ReleaseLineImplementation", "TransportManager.RayCast",
                "TransportManager.CheckCompletionMilestones", "TransportManager.UpdateData",
                "PublicTransportDetailPanel.RefreshLines", "TransportTool.EnsureTempLine", "BarChartBar.TouristPercentageInSightseeingBuses",
            })
                Latki.Zamien(metoda, Gdzie.Porownanie, 256, m);

            Latki.Zaloz(typeof(TransportManager.Data), "Deserialize", typeof(Linie), nameof(PrzedWczytaniem), nameof(PoWczytaniu));
            Latki.Zaloz(typeof(LoadingManager), "LoadLevelComplete", typeof(Linie), nameof(UstawZnacznik), null);
            // Gra symuluje jedną linię na klatkę: numer = klatka & 255, więc linie 256–511 nie dostawały kroku symulacji
            // (zero pojazdów, brak budżetu). Dokładamy w tej samej klatce linię o numerze +256 – ten sam rytm co reszta.
            if (PoprawkaIPT) Latki.Zaloz(typeof(TransportManager), "SimulationStepImpl", typeof(Linie), null, nameof(KrokLiniiPowyzej256));
            Log.Info("Linie transportu: limit " + Maks + ".");
        }

        private static TransportManager M => Singleton<TransportManager>.instance;

        // Przy tworzeniu poziomu i po odczycie zapisu: tablica linii i wszystkie tablice zależne od jej rozmiaru.
        internal static void Powieksz()
        {
            if (!Aktywny || !Singleton<TransportManager>.exists) return;
            var tm = M;
            tm.m_lines = Tablice.Powieksz(tm.m_lines, Maks, l => l.m_flags != TransportLine.Flags.None);
            int n = (int)tm.m_lines.m_size;
            Tablice.PowiekszPole<Mesh[]>(tm, "m_lineMeshes", n);
            Tablice.PowiekszPole<RenderGroup.MeshData[]>(tm, "m_lineMeshData", n);
            Tablice.PowiekszPole<TransportManager.LineSegment[]>(tm, "m_lineSegments", n);
            Tablice.PowiekszPole<Bezier3[]>(tm, "m_lineCurves", n);
            tm.m_updatedLines = Tablice.Powieksz(tm.m_updatedLines, n >> 6);
        }

        // Odczyt: tyle wpisów, ile ma tablica – czyli rozmiar, z jakim miasto zapisano.
        private static void PrzedWczytaniem()
        {
            wczytany = RozmiarZapisu.Odczytaj(RozmiarZapisu.Slownik, Nazwa, Vanilla, null, 0);
            var tm = M;
            if (tm.m_lines.m_size != wczytany)
            {
                if (wczytany > Vanilla && !Aktywny)
                    Log.Blad("Linie transportu: zapis ma " + wczytany + " linii – do jego odczytu potrzebny jest pełny tryb.");
                tm.m_lines = new Array16<TransportLine>(wczytany);
            }
        }

        private static void PoWczytaniu()
        {
            Powieksz();
            if (PoprawkaIPT) NajnizszeNumeryNajpierw();
        }
        internal static bool PoprawkaIPT = true;   // linie 256–511: krok symulacji + najniższe wolne numery

        // Gra przy odczycie zwalnia wolne numery rosnąco, więc pierwsza nowa linia dostawała numer 511 (szczyt listy).
        // Układamy listę wolnych tak, żeby gra rozdawała najpierw najniższe numery (jak przy limicie 256) – mody
        // z tablicami linii na sztywno (np. 256 wpisów) dłużej działają bez zmian.
        private static void NajnizszeNumeryNajpierw()
        {
            if (!Aktywny || !Singleton<TransportManager>.exists) return;
            var linie = M.m_lines;
            linie.ClearUnused();
            for (uint i = linie.m_size - 1; i >= 1; i--)
                if (linie.m_buffer[i].m_flags == TransportLine.Flags.None)
                    linie.ReleaseItem((ushort)i);
        }

        internal static bool DiagLinii = false;   // TYMCZASOWO: diagnostyka przerw w liniach
        static int diagTras;

        // Przerwy na liniach: dla każdej linii idziemy po przystankach (węzły) i odcinkach między nimi.
        // Odbicia (refleksja), bo w pełnym trybie typy numerów węzłów/odcinków/pasów są poszerzone.
        static void DiagTras()
        {
            try
            {
                var tm = M; var nm = Singleton<NetManager>.instance; var pm = Singleton<PathManager>.instance;
                Array wezly = nm.m_nodes.GetType().GetField("m_buffer").GetValue(nm.m_nodes) as Array;
                Array odcinki = nm.m_segments.GetType().GetField("m_buffer").GetValue(nm.m_segments) as Array;
                Array sciezki = pm.m_pathUnits.GetType().GetField("m_buffer").GetValue(pm.m_pathUnits) as Array;
                var tLinia = typeof(TransportLine); var fStops = tLinia.GetField("m_stops");
                var tWezel = typeof(NetNode); var fLane = tWezel.GetField("m_lane"); var fPoz = tWezel.GetField("m_position"); var fProb = tWezel.GetField("m_problems");
                var mSeg = tWezel.GetMethod("GetSegment", new[] { typeof(int) });
                var tOdc = typeof(NetSegment); var fStart = tOdc.GetField("m_startNode"); var fEnd = tOdc.GetField("m_endNode"); var fPath = tOdc.GetField("m_path"); var fFlagi = tOdc.GetField("m_flags");
                var fPff = typeof(PathUnit).GetField("m_pathFindFlags");
                int[] liniiZProblem = new int[2], bezSciezki = new int[2], nieudane = new int[2], niegotowe = new int[2], bezPasa = new int[2], przystankow = new int[2], linii = new int[2];
                var przyklady = new System.Text.StringBuilder(); int ilePrz = 0;
                var przyczyny = new Dictionary<string, int>();
                for (uint l = 1; l < tm.m_lines.m_size; l++)
                {
                    var fl = tm.m_lines.m_buffer[l].m_flags;
                    if ((fl & (TransportLine.Flags.Created | TransportLine.Flags.Temporary)) != TransportLine.Flags.Created) continue;
                    int g = l >= Vanilla ? 1 : 0; linii[g]++;
                    object linia = tm.m_lines.m_buffer[l];
                    uint start = Convert.ToUInt32(fStops.GetValue(linia)), w = start; int krok = 0; bool problem = false;
                    while (w != 0 && krok++ < 500)
                    {
                        object wez = wezly.GetValue((long)w);
                        przystankow[g]++;
                        if (Convert.ToUInt32(fLane.GetValue(wez)) == 0) { bezPasa[g]++; problem = true; Dopisz(ref ilePrz, przyklady, l, w, "przystanek bez pasa", fPoz.GetValue(wez)); }
                        uint nast = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            uint s = Convert.ToUInt32(mSeg.Invoke(wez, new object[] { i }));
                            if (s == 0) continue;
                            object odc = odcinki.GetValue((long)s);
                            if (Convert.ToUInt32(fStart.GetValue(odc)) != w) continue;
                            uint p = Convert.ToUInt32(fPath.GetValue(odc));
                            var sf = (NetSegment.Flags)fFlagi.GetValue(odc);
                            if (p == 0) { bezSciezki[g]++; problem = true; string pr = Przyczyna(tm.m_lines.m_buffer[l].Info, s, odc, odcinki, wezly); przyczyny.TryGetValue(pr, out int ilePr); przyczyny[pr] = ilePr + 1; Dopisz(ref ilePrz, przyklady, l, w, "odcinek " + s + " bez trasy (" + pr + ")", fPoz.GetValue(wez)); }
                            else
                            {
                                byte pf = Convert.ToByte(fPff.GetValue(sciezki.GetValue((long)p)));
                                if ((pf & 4) == 0) { if ((pf & 8) != 0 || (sf & NetSegment.Flags.PathFailed) != 0) { nieudane[g]++; Dopisz(ref ilePrz, przyklady, l, w, "odcinek " + s + " trasa nieudana", fPoz.GetValue(wez)); } else niegotowe[g]++; problem = true; }
                            }
                            nast = Convert.ToUInt32(fEnd.GetValue(odc));
                            break;
                        }
                        w = nast; if (w == start) break;
                    }
                    if (problem) liniiZProblem[g]++;
                }
                Log.Info("Przerwy w liniach (diagnostyka " + (++diagTras) + "): linie <256 / ≥256: " + linii[0] + " / " + linii[1]
                    + " | z problemem " + liniiZProblem[0] + " / " + liniiZProblem[1] + " | przystanków " + przystankow[0] + " / " + przystankow[1]
                    + " | przystanek bez pasa " + bezPasa[0] + " / " + bezPasa[1] + " | odcinek bez trasy " + bezSciezki[0] + " / " + bezSciezki[1]
                    + " | trasa nieudana " + nieudane[0] + " / " + nieudane[1] + " | trasa w toku " + niegotowe[0] + " / " + niegotowe[1]
                    + "\n   przyczyny: " + string.Join(", ", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(przyczyny, kv => kv.Key + " " + kv.Value))) + przyklady);
            }
            catch (Exception e) { Log.Blad("Diagnostyka przerw w liniach: " + e); }
        }
        // Odtwarza warunki TransportLineAI.StartPathFind (bez tworzenia trasy) i mówi, który krok zawodzi.
        static System.Reflection.MethodInfo mZnajdz, mPas;
        static string Przyczyna(TransportInfo info, uint s, object odc, Array odcinki, Array wezly)
        {
            try
            {
                if (info == null) return "brak info linii";
                var tOdc = typeof(NetSegment); var tWez = typeof(NetNode);
                uint a = Convert.ToUInt32(tOdc.GetField("m_startNode").GetValue(odc)), b = Convert.ToUInt32(tOdc.GetField("m_endNode").GetValue(odc));
                var mSeg = tWez.GetMethod("GetSegment", new[] { typeof(int) });
                foreach (uint n in new[] { a, b })
                {
                    object wn = wezly.GetValue((long)n);
                    if ((((NetNode.Flags)tWez.GetField("m_flags").GetValue(wn)) & NetNode.Flags.Ambiguous) == 0) continue;
                    for (int i = 0; i < 8; i++)
                    {
                        uint s2 = Convert.ToUInt32(mSeg.Invoke(wn, new object[] { i }));
                        if (s2 != 0 && s2 != s && Convert.ToUInt32(tOdc.GetField("m_path").GetValue(odcinki.GetValue((long)s2))) != 0)
                            return n == a ? "niejednoznaczny poczatek" : "niejednoznaczny koniec";
                    }
                }
                if (mZnajdz == null)
                    foreach (var m in typeof(PathManager).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public))
                    {
                        var ps = m.GetParameters();
                        if (m.Name == "FindPathPosition" && ps.Length == 16 && ps[2].ParameterType == typeof(ItemClass.Service) && ps[6].ParameterType == typeof(VehicleInfo.VehicleType)) { mZnajdz = m; break; }
                    }
                if (mPas == null) mPas = typeof(TransportLineAI).GetMethod("GetStopLane", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                var vt = info.m_vehicleType;
                var pPos = typeof(PathUnit.Position);
                for (int k = 0; k < 2; k++)
                {
                    object wn = wezly.GetValue((long)(k == 0 ? a : b));
                    var poz = (Vector3)tWez.GetField("m_position").GetValue(wn);
                    var arg = new object[] { poz, info.m_netService, info.m_secondaryNetService, NetInfo.LaneType.Pedestrian, VehicleInfo.VehicleType.None, VehicleInfo.VehicleCategory.None, vt, true, false, 32f, false, true, null, null, null, null };
                    if (!(bool)mZnajdz.Invoke(null, arg)) return k == 0 ? "brak drogi przy poczatku" : "brak drogi przy koncu";
                    object pa = arg[12], pb = arg[13];
                    if (((NetNode.Flags)tWez.GetField("m_flags").GetValue(wn) & NetNode.Flags.Fixed) != 0) pb = Activator.CreateInstance(pPos);
                    bool la = false, lb = false;
                    if (vt != VehicleInfo.VehicleType.None)
                    {
                        var x = new object[] { pa, vt, info.vehicleCategory }; la = (bool)mPas.Invoke(null, x);
                        var y = new object[] { pb, vt, info.vehicleCategory }; lb = (bool)mPas.Invoke(null, y);
                    }
                    else la = Convert.ToUInt32(pPos.GetField("m_segment").GetValue(pa)) != 0 || Convert.ToUInt32(pPos.GetField("m_segment").GetValue(pb)) != 0;
                    if (vt != VehicleInfo.VehicleType.None && !la && !lb) return k == 0 ? "brak pasa przy poczatku" : "brak pasa przy koncu";
                    if (vt == VehicleInfo.VehicleType.None && !la) return k == 0 ? "brak pasa przy poczatku" : "brak pasa przy koncu";
                }
                return "warunki OK (CreatePath / zwolniona)";
            }
            catch (Exception e) { return "blad diag: " + (e.InnerException ?? e).Message; }
        }

        static void Dopisz(ref int ile, System.Text.StringBuilder sb, uint linia, uint wezel, string co, object poz)
        {
            if (++ile > 15) return;
            sb.Append("\n   linia " + linia + " (nr " + Singleton<TransportManager>.instance.m_lines.m_buffer[linia].m_lineNumber + "), przystanek " + wezel + ": " + co + ", poz " + poz);
        }

        private static void KrokLiniiPowyzej256(int subStep)
        {
            if (subStep == 0) return;
            if (DiagLinii && (Singleton<SimulationManager>.instance.m_currentFrameIndex & 0xFFF) == 2048) DiagTras();
            var tm = M;
            uint klatka = Singleton<SimulationManager>.instance.m_currentFrameIndex;
            if (DiagLinii && (klatka & 0xFFF) == 0)
            {
                int linii = 0, pojazdow = 0, bezPojazdow = 0;
                for (uint i = Vanilla; i < tm.m_lines.m_size; i++)
                {
                    if ((tm.m_lines.m_buffer[i].m_flags & TransportLine.Flags.Complete) == 0) continue;
                    linii++;
                    int ile = 0; ushort v = tm.m_lines.m_buffer[i].m_vehicles;
                    while (v != 0 && ile < 1000) { ile++; v = Singleton<VehicleManager>.instance.m_vehicles.m_buffer[v].m_nextLineVehicle; }
                    pojazdow += ile; if (ile == 0) bezPojazdow++;
                }
                Log.Info("Linie transportu (diagnostyka): linii o numerze ≥ 256: " + linii + ", pojazdów na nich: " + pojazdow + ", linii bez pojazdów: " + bezPojazdow);
            }
            uint j = (klatka & 0xFF) + Vanilla;
            for (; j < tm.m_lines.m_size; j += Vanilla)
            {
                var flagi = tm.m_lines.m_buffer[j].m_flags;
                if ((flagi & (TransportLine.Flags.Created | TransportLine.Flags.Temporary)) == TransportLine.Flags.Created)
                    tm.m_lines.m_buffer[j].SimulationStep((ushort)j);
            }
        }

        private static void UstawZnacznik()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null || !Singleton<TransportManager>.exists) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                RozmiarZapisu.Ustaw(dane.m_modOverride, Nazwa, M.m_lines.m_size, Vanilla, null, 0);
            }
            if (DiagLinii) DiagTras();
        }


        // ---------- Zgodność z modami transportu ----------
        // Mody, które mają limit 256 linii (albo 32 768 węzłów) wpisany na sztywno. Szukamy ich klas po nazwie
        // w każdym wczytanym zestawie (obie wersje TLM mają inne przestrzenie nazw).
        // Porownanie = podmiana tylko w porównaniach (kontrola numeru linii), Wszedzie = każde wystąpienie w metodzie.
        internal struct RegulaModu
        {
            internal string Klasa; internal string[] Metody; internal int Skad; internal Func<int> Dokad; internal bool TylkoPorownania;
        }

        private static readonly RegulaModu[] RegulyModow =
        {
            // Improved Public Transport 2 i 3: dane linii LineData[256] – odczyt i zapis.
            new RegulaModu { Klasa = "CachedTransportLineData", Metody = new[] { "TryLoadData", "OnSaveData" }, Skad = 256, Dokad = () => (int)Maks },
            // IPT 2: dane przystanków NodeData[32768] (węzły gry).
            new RegulaModu { Klasa = "CachedNodeData", Metody = new[] { "TryLoadData", "OnSaveData" }, Skad = 32768, Dokad = () => Siatka.Wezly ? (int)Siatka.Maks : 32768 },
            // Transport Lines Manager 14.4 / 14.7: kontrola numeru linii („nieprawidłowa linia” przy numerze ≥ 256).
            new RegulaModu { Klasa = "UVMPublicTransportWorldInfoPanel", Metody = new[] { "OnSetTarget", "UpdateBindings" }, Skad = 256, Dokad = () => (int)Maks, TylkoPorownania = true },
            new RegulaModu { Klasa = "UVMLineListItem", Metody = new[] { "SetLineID" }, Skad = 256, Dokad = () => (int)Maks, TylkoPorownania = true },
            new RegulaModu { Klasa = "TLMStationUtils", Metody = new[] { "GetStationName" }, Skad = 256, Dokad = () => (int)Maks, TylkoPorownania = true },
            // TLM: statystyki linii (256) i przystanków (32 768 = węzły gry) w tablicach o stałym rozmiarze.
            new RegulaModu { Klasa = "TLMTransportLineStatusesManager", Metody = new[] { ".ctor", "SimulationStepImpl" }, Skad = 256, Dokad = () => (int)Maks },
            new RegulaModu { Klasa = "TLMTransportLineStatusesManager", Metody = new[] { ".ctor", "SimulationStepImpl" }, Skad = 32768, Dokad = () => Siatka.Wezly ? (int)Siatka.Maks : 32768 },
        };

        internal static readonly Dictionary<System.Reflection.MethodBase, List<RegulaModu>> regulyMetod = new Dictionary<System.Reflection.MethodBase, List<RegulaModu>>();
        private static bool modyZalatane;

        // Wołane przy tworzeniu poziomu (wtedy wszystkie mody są już wczytane), łatki zakładane raz.
        internal static void ZgodnoscModow()
        {
            if (!Aktywny || modyZalatane) return;
            modyZalatane = true;
            const System.Reflection.BindingFlags flagi = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var zestaw in AppDomain.CurrentDomain.GetAssemblies())
            {
                string nazwaZestawu = zestaw.GetName().Name;
                if (!nazwaZestawu.StartsWith("ImprovedPublicTransport", StringComparison.Ordinal) && !nazwaZestawu.StartsWith("TransportLinesManager", StringComparison.Ordinal))
                    continue;
                Type[] typy;
                try { typy = zestaw.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { typy = e.Types; }
                foreach (var typ in typy)
                {
                    if (typ == null) continue;
                    if (typ.Name == "CachedTransportLineData") PowiekszZamkiIPT(typ);
                    if (zestaw.GetName().Name == "ImprovedPublicTransport2" && !Latki.TrybTestu) ZalozIPT2(typ, flagi);
                    foreach (var r in RegulyModow)
                    {
                        if (typ.Name != r.Klasa) continue;
                        foreach (string nazwa in r.Metody)
                        {
                            var metody = new List<System.Reflection.MethodBase>();
                            if (nazwa == ".ctor") metody.AddRange(typ.GetConstructors(flagi));
                            else foreach (var m in typ.GetMethods(flagi)) if (m.Name == nazwa && !m.IsAbstract && !m.IsGenericMethodDefinition) metody.Add(m);
                            foreach (var m in metody)
                            {
                                if (!regulyMetod.TryGetValue(m, out var lista)) regulyMetod[m] = lista = new List<RegulaModu>();
                                lista.Add(r);
                            }
                        }
                    }
                }
            }
            if (Latki.TrybTestu) return;
            var tr = new HarmonyMethod(typeof(Linie), nameof(TranspilerModow));
            foreach (var m in new List<System.Reflection.MethodBase>(regulyMetod.Keys))
            {
                try
                {
                    Latki.Harmony.Patch(m, transpiler: tr);
                    Log.Info("Linie transportu – zgodność: " + m.DeclaringType.Assembly.GetName().Name + " " + m.DeclaringType.Name + "." + m.Name);
                }
                catch (Exception e)
                {
                    Log.Blad("Linie transportu – nie udało się dostosować " + m.DeclaringType?.Name + "." + m.Name + ": " + e.Message);
                }
            }
        }

        // IPT 4: kolejki pojazdów linii chronione tablicą zamków `QueueLocks = new object[256]` (pole statyczne, tworzone przy
        // pierwszym użyciu klasy – podmiana stałej w .cctor mogłaby przyjść za późno). Linie ≥ 256 wychodziły poza nią
        // (IndexOutOfRange w Dequeue/EnqueuedVehiclesCount). Dokładamy zamki do 512, istniejące zostają te same.
        private static void PowiekszZamkiIPT(Type typ)
        {
            try
            {
                var pole = typ.GetField("QueueLocks", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (pole == null || pole.FieldType != typeof(object[])) return;
                var stare = pole.GetValue(null) as object[];
                int n = stare?.Length ?? 0;
                if (n >= (int)Maks) return;
                var nowe = new object[Maks];
                for (int i = 0; i < nowe.Length; i++) nowe[i] = i < n ? stare[i] : new object();
                pole.SetValue(null, nowe);
                Log.Info("Linie transportu – zgodność: " + typ.Assembly.GetName().Name + " CachedTransportLineData.QueueLocks " + n + " → " + Maks);
            }
            catch (Exception e) { Log.Blad("Linie transportu – nie udało się powiększyć zamków kolejek IPT: " + e.Message); }
        }

        // 17.12 (Discord, 33One): IPT 2 ma dane pojazdów na 16 384 sztuki (Init dostaje tę liczbę) i przy starcie miasta przegląda budynki
        // licznikiem ushort do długości tablicy. Przy 65 536 budynkach (tryb podstawowy) licznik nigdy tam nie dochodzi i gra wisi.
        // W pełnym trybie licznik jest już uint, więc tam zostaje oryginał.
        private static System.Reflection.MethodInfo iptBudynek;
        private static System.Reflection.FieldInfo iptZajezdnie;
        private static void ZalozIPT2(Type typ, System.Reflection.BindingFlags flagi)
        {
            try
            {
                if (typ.Name == "CachedVehicleData")
                {
                    Latki.Harmony.Patch(typ.GetMethod("Init", flagi), prefix: new HarmonyMethod(typeof(Linie), nameof(PrzedPojazdamiIPT2)));
                    Log.Info("Linie transportu – zgodność: ImprovedPublicTransport2 CachedVehicleData.Init");
                }
                else if (typ.Name == "BuildingExtension" && !Gra.Przerobiona)
                {
                    iptBudynek = typ.GetMethod("ObserveBuilding", flagi, null, new[] { typeof(ushort) }, null);
                    iptZajezdnie = typ.GetField("_depotMap", flagi);
                    if (iptBudynek == null || iptZajezdnie == null) return;
                    Latki.Harmony.Patch(typ.GetMethod("Init", flagi), prefix: new HarmonyMethod(typeof(Linie), nameof(BudynkiIPT2)));
                    Log.Info("Linie transportu – zgodność: ImprovedPublicTransport2 BuildingExtension.Init");
                }
            }
            catch (Exception e) { Log.Blad("Linie transportu – nie udało się dostosować IPT 2 (" + typ.Name + "): " + e.Message); }
        }

        private static void PrzedPojazdamiIPT2(ref int __0) => __0 = Math.Max(__0, (int)Singleton<VehicleManager>.instance.m_vehicles.m_size);

        private static bool BudynkiIPT2()
        {
            var bufor = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            if (bufor.Length <= ushort.MaxValue) return true;
            iptZajezdnie.SetValue(null, Activator.CreateInstance(iptZajezdnie.FieldType));
            var arg = new object[1];
            for (int i = 1; i <= ushort.MaxValue; i++)
            {
                if (bufor[i].m_flags == Building.Flags.None) continue;
                arg[0] = (ushort)i;
                iptBudynek.Invoke(null, arg);
            }
            return false;
        }

        internal static IEnumerable<CodeInstruction> TranspilerModow(System.Reflection.MethodBase __originalMethod, IEnumerable<CodeInstruction> instructions)
        {
            var lista = new List<CodeInstruction>(instructions);
            if (!regulyMetod.TryGetValue(__originalMethod, out var reguly)) return lista;
            int trafienia = 0;
            for (int i = 0; i < lista.Count; i++)
            {
                if (lista[i].opcode != System.Reflection.Emit.OpCodes.Ldc_I4 || !(lista[i].operand is int w)) continue;
                var nastepny = i + 1 < lista.Count ? lista[i + 1].opcode : System.Reflection.Emit.OpCodes.Nop;
                foreach (var r in reguly)
                    if (r.Skad == w && (!r.TylkoPorownania || Latki.JestPorownaniem(nastepny)))
                    {
                        int dokad = r.Dokad();
                        if (dokad != w) { lista[i].operand = dokad; trafienia++; }
                        break;
                    }
            }
            if (trafienia == 0) Log.Info("Linie transportu – zgodność: brak stałych do podmiany w " + __originalMethod.DeclaringType?.Name + "." + __originalMethod.Name);
            return lista;
        }
    }
}
