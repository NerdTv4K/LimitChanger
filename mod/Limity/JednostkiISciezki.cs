using System;
using System.Collections.Generic;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // Rozmiar tablicy zapisany w pliku miasta. Gra zapisuje pełną długość tablic (buffer.Length), więc przy wczytaniu
    // trzeba znać rozmiar, z jakim miasto było zapisane. Klucz: "User/Limity Bez Granic/<Nazwa> <rozmiar>".
    // Starsze zapisy: klucze modów More CitizenUnits / More PathUnits (rozmiar x2).
    internal static class RozmiarZapisu
    {
        internal const string Prefiks = "User/Limity Bez Granic/";

        internal static Dictionary<string, bool> Slownik => Singleton<SimulationManager>.instance?.m_metaData?.m_modOverride;

        internal static uint Odczytaj(Dictionary<string, bool> s, string nazwa, uint vanilla, string staryKlucz, uint staryRozmiar)
        {
            if (s == null) return vanilla;
            string poczatek = Prefiks + nazwa + " ";
            foreach (var kv in s)
                if (kv.Value && kv.Key.StartsWith(poczatek, StringComparison.Ordinal) && uint.TryParse(kv.Key.Substring(poczatek.Length), out uint r) && r >= vanilla)
                    return r;
            if (staryKlucz != null && s.TryGetValue(staryKlucz, out bool jest) && jest) return staryRozmiar;
            return vanilla;
        }

        // Znacznik zgodny z faktycznym rozmiarem. Klucz starego moda tylko przy jego rozmiarze – inaczej tamten mod
        // wczytałby zapis z błędną długością tablicy.
        internal static void Ustaw(Dictionary<string, bool> s, string nazwa, uint rozmiar, uint vanilla, string staryKlucz, uint staryRozmiar)
        {
            if (s == null) return;
            string poczatek = Prefiks + nazwa + " ";
            var doUsuniecia = new List<string>();
            foreach (var k in s.Keys) if (k.StartsWith(poczatek, StringComparison.Ordinal)) doUsuniecia.Add(k);
            foreach (var k in doUsuniecia) s.Remove(k);
            if (rozmiar > vanilla) s[poczatek + rozmiar] = true;
            if (staryKlucz != null)
            {
                if (rozmiar == staryRozmiar) s[staryKlucz] = true;
                else s.Remove(staryKlucz);
            }
        }
    }

    // Wspólny schemat dla limitów z numerem uint (Array32): wczytanie w rozmiarze z zapisu, potem powiększenie.
    internal abstract class LimitDuzy
    {
        internal string Nazwa, StaryKlucz, StaryMod, Grupa;   // Grupa = klucz wyboru gracza (Wybor)
        internal uint Vanilla, Maks, StaryRozmiar;
        internal bool Aktywny;
        private uint wczytany;

        protected abstract uint Rozmiar { get; }
        protected abstract void UstawRozmiar(uint rozmiar);      // nowa pusta tablica (przed wczytaniem)
        internal abstract void Powieksz();                        // powiększenie z zachowaniem zawartości
        protected abstract Type DaneTyp { get; }                  // XxxManager.Data
        protected abstract bool ManagerIstnieje { get; }

        internal void Zastosuj()
        {
            if (StaryMod != null && Latki.WlaczonyMod(StaryMod))
            {
                Log.Info(Nazwa + ": włączony jest " + StaryMod + " – zostawiam ten limit jemu.");
                return;
            }
            if (Grupa != null && !Wybor.Wlaczony(Grupa)) { Wybor.Uwaga(Grupa); return; }
            Aktywny = true;
            Rejestruj();
            Log.Info(Nazwa + ": limit " + Maks.ToString("#,0").Replace(",", " ") + ".");
        }

        protected abstract void Rejestruj();

        internal void PrzedWczytaniem()
        {
            wczytany = RozmiarZapisu.Odczytaj(RozmiarZapisu.Slownik, Nazwa, Vanilla, StaryKlucz, StaryRozmiar);
            if (Rozmiar != wczytany) UstawRozmiar(wczytany);
        }

        internal void PoWczytaniu()
        {
            if (Aktywny) Powieksz();
            else if (wczytany > Vanilla) Log.Blad(Nazwa + ": zapis ma powiększoną tablicę, a limit jest wyłączony.");
        }

        internal void UstawZnacznik()
        {
            if (ManagerIstnieje) RozmiarZapisu.Ustaw(RozmiarZapisu.Slownik, Nazwa, Rozmiar, Vanilla, StaryKlucz, StaryRozmiar);
        }
    }

    // Mieszkańcy 1 048 576 → 4 194 304 (ID uint; InstanceID mieści 24 bity = 16,7 mln).
    internal sealed class LimitMieszkancow : LimitDuzy
    {
        internal LimitMieszkancow() { Nazwa = "Mieszkancy"; Grupa = "mieszkancy"; Vanilla = 1048576u; Maks = 4194304u; }
        private static CitizenManager M => Singleton<CitizenManager>.instance;
        protected override uint Rozmiar => M.m_citizens.m_size;
        protected override void UstawRozmiar(uint r) => M.m_citizens = new Array32<Citizen>(r);
        internal override void Powieksz() => M.m_citizens = Tablice.Powieksz(M.m_citizens, Maks, c => c.m_flags != Citizen.Flags.None);
        protected override Type DaneTyp => typeof(CitizenManager.Data);
        protected override bool ManagerIstnieje => Singleton<CitizenManager>.exists;

        protected override void Rejestruj()
        {
            // Symulacja: 4096 porcji – po 256 mieszkańców w grze, u nas Maks / 4096.
            Latki.Zamien("CitizenManager.SimulationStepImpl", Gdzie.Mnozenie, 256, (int)(Maks / 4096));
            foreach (string m in new[] { "CinematicCameraController.GetCitizenWithName", "CinematicCameraController.GetNearestCitizen" })
                Latki.Zamien(m, Gdzie.Wszedzie, 1048576, (int)Maks);
            Latki.Zamien("CinematicCameraController.GetRandomCitizen", Gdzie.Wszedzie, 1048576, (int)Maks, 1048575, (int)Maks - 1);
            Latki.Zamien("MessageManager.GetRandomResidentID", Gdzie.Wszedzie, 1048575, (int)Maks - 1);
        }
    }

    // Jednostki mieszkańców 524 288 → 4 194 304. Zapisy z More CitizenUnits (x2) czytane poprawnie.
    internal sealed class LimitJednostek : LimitDuzy
    {
        // Limitem zarządzamy zawsze my (także przy włączonym More CitizenUnits – patrz ZgodnoscMore).
        internal LimitJednostek() { Nazwa = "Jednostki"; Grupa = "mieszkancy"; Vanilla = 524288u; Maks = 4194304u; StaryKlucz = "User/More CitizenUnits x2"; StaryRozmiar = 1048576u; }
        private static CitizenManager M => Singleton<CitizenManager>.instance;
        protected override uint Rozmiar => M.m_units.m_size;
        protected override void UstawRozmiar(uint r) => M.m_units = new Array32<CitizenUnit>(r);
        internal override void Powieksz() => M.m_units = Tablice.Powieksz(M.m_units, Maks, u => u.m_flags != 0);
        protected override Type DaneTyp => typeof(CitizenManager.Data);
        protected override bool ManagerIstnieje => Singleton<CitizenManager>.exists;

        protected override void Rejestruj()
        {
            // Jednostki: 4096 porcji – po 128 w grze, u nas Maks / 4096.
            Latki.Zamien("CitizenManager.SimulationStepImpl", Gdzie.Mnozenie, 128, (int)(Maks / 4096));
        }
    }

    // Ścieżki (wyznaczanie tras) 262 144 → 1 048 576. Zapisy z More PathUnits (x2) czytane poprawnie.
    internal sealed class LimitSciezek : LimitDuzy
    {
        internal LimitSciezek() { Nazwa = "Sciezki"; Grupa = "sciezki"; Vanilla = 262144u; Maks = 1048576u; StaryKlucz = "User/More PathUnits x2"; StaryRozmiar = 524288u; }
        private static PathManager M => Singleton<PathManager>.instance;
        protected override uint Rozmiar => M.m_pathUnits.m_size;
        protected override void UstawRozmiar(uint r) => M.m_pathUnits = new Array32<PathUnit>(r);
        protected override Type DaneTyp => typeof(PathManager.Data);
        protected override bool ManagerIstnieje => Singleton<PathManager>.exists;

        internal override void Powieksz()
        {
            M.m_pathUnits = Tablice.Powieksz(M.m_pathUnits, Maks, p => p.m_simulationFlags != 0);
            // Wątki wyznaczania tras trzymają własne odwołanie do tablicy – trzeba je podmienić.
            var watki = Traverse.Create(M).Field("m_pathfinds").GetValue<PathFind[]>();
            if (watki != null)
                foreach (var watek in watki)
                    if (watek != null) Traverse.Create(watek).Field("m_pathUnits").SetValue(M.m_pathUnits);
        }

        protected override void Rejestruj()
        {
            Latki.Zamien("PathManager.ReleasePath", Gdzie.Wszedzie, 262144, (int)Maks);
            Latki.Zamien("PathVisualizer.AddPathsImpl", Gdzie.Wszedzie, 262144, (int)Maks);
        }
    }

    // Pasy ruchu 262 144 → 1 048 576. Wyszukiwanie tras (PathFind) ma tablice na każdy pas – też powiększane.
    internal sealed class LimitPasow : LimitDuzy
    {
        internal LimitPasow() { Nazwa = "Pasy"; Grupa = "drogi"; Vanilla = 262144u; Maks = 1048576u; }
        private static NetManager M => Singleton<NetManager>.instance;
        protected override uint Rozmiar => M.m_lanes.m_size;
        protected override void UstawRozmiar(uint r) => M.m_lanes = new Array32<NetLane>(r);
        protected override Type DaneTyp => typeof(NetManager.Data);
        protected override bool ManagerIstnieje => Singleton<NetManager>.exists;

        internal override void Powieksz()
        {
            M.m_lanes = Tablice.Powieksz(M.m_lanes, Maks, l => l.m_flags != 0);
            if (Singleton<PathManager>.exists)
            {
                var watki = Traverse.Create(Singleton<PathManager>.instance).Field("m_pathfinds").GetValue<PathFind[]>();
                if (watki != null) foreach (var w in watki) if (w != null) PowiekszPathFind(w);
            }
        }

        internal void PowiekszPathFind(PathFind w)
        {
            // Nowe miejsca m_laneLocation = 0xFFFF0000 (jak przy zerowaniu w PathFindImplementation).
            Tablice.PowiekszPole<uint>(w, "m_laneLocation", (int)Maks, 0xFFFF0000u);
            Tablice.PowiekszPole<PathUnit.Position>(w, "m_laneTarget", (int)Maks);
        }

        protected override void Rejestruj()
        {
            Latki.Zamien("NetManager.CheckLimits", Gdzie.Wszedzie, 258048, (int)Maks - 4096);
            Latki.Zamien("PathFind.PathFindImplementation", Gdzie.Porownanie, 262144, (int)Maks);
            Latki.Zaloz(typeof(PathFind), "Awake", typeof(DuzeLimity), null, nameof(DuzeLimity.PoAwakePathFind));
        }
    }

    // More CitizenUnits / More PathUnits: ich transpiler w XxxManager.Data.Deserialize wstawia na sztywno liczbę wpisów
    // do odczytu (524 288 / 1 048 576 albo 262 144 / 524 288), a ich postfix czyści wpisy powyżej rozmiaru vanilla.
    // Przy naszych tablicach (4 194 304 / 1 048 576) odczyt rozjeżdżał się z zapisem („tag mismatch”) i symulacja padała.
    // Nie wyłączamy tamtych modów – podpinamy się tak, by czytały tyle, ile ma tablica ustawiona przez nas wg znacznika
    // zapisu, i pomijamy ich prefiks/postfiks odczytu (rozmiar i czyszczenie należą do nas).
    internal static class ZgodnoscMore
    {
        internal static void Zastosuj()
        {
            Podepnij("MoreCitizenUnits.CitizenDeserialize", typeof(CitizenManager.Data), "More CitizenUnits");
            Podepnij("MorePathUnits.PathDeserialize", typeof(PathManager.Data), "More PathUnits");
        }

        private static void Podepnij(string typ, Type dane, string nazwa)
        {
            Type t = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { t = z.GetType(typ, false); } catch { }
                if (t != null) break;
            }
            if (t == null) return;
            try
            {
                // Nasz transpiler (na końcu kolejki) podmienia wstawione przez tamten mod wywołanie rozmiaru na nasze.
                Latki.Harmony.Patch(AccessTools.Method(dane, "Deserialize"),
                    transpiler: new HarmonyMethod(typeof(ZgodnoscMore), nameof(Transpiler)) { priority = Priority.Last });
                foreach (var m in new[] { "Prefix", "Postfix" })
                {
                    var met = AccessTools.Method(t, m);
                    if (met != null) Latki.Harmony.Patch(met, prefix: new HarmonyMethod(typeof(ZgodnoscMore), nameof(Pomin)));
                }
                Log.Info(nazwa + ": odczyt zapisu przejmuje Limit Changer (rozmiar wg znacznika zapisu).");
            }
            catch (Exception e)
            {
                Log.Blad(nazwa + ": nie udało się dostosować odczytu: " + e.Message);
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instrukcje)
        {
            var jednostki = AccessTools.Method(typeof(ZgodnoscMore), nameof(RozmiarJednostek));
            var sciezki = AccessTools.Method(typeof(ZgodnoscMore), nameof(RozmiarSciezek));
            foreach (var i in instrukcje)
            {
                if ((i.opcode == System.Reflection.Emit.OpCodes.Call || i.opcode == System.Reflection.Emit.OpCodes.Callvirt) && i.operand is System.Reflection.MethodInfo m)
                {
                    string t = m.DeclaringType?.FullName;
                    if (t == "MoreCitizenUnits.CitizenDeserialize" && m.Name == "get_DeserialiseSize") { i.opcode = System.Reflection.Emit.OpCodes.Call; i.operand = jednostki; }
                    else if (t == "MorePathUnits.PathDeserialize" && m.Name == "get_DeserializeSize") { i.opcode = System.Reflection.Emit.OpCodes.Call; i.operand = sciezki; }
                }
                yield return i;
            }
        }

        private static bool Pomin() => false;

        public static uint RozmiarJednostek() => (uint)Singleton<CitizenManager>.instance.m_units.m_buffer.Length;

        public static int RozmiarSciezek() => Singleton<PathManager>.instance.m_pathUnits.m_buffer.Length;
    }

    // Rejestr dużych limitów i wspólne łatki wczytywania/zapisu.
    internal static class DuzeLimity
    {
        internal static readonly LimitMieszkancow Mieszkancy = new LimitMieszkancow();
        internal static readonly LimitJednostek Jednostki = new LimitJednostek();
        internal static readonly LimitSciezek Sciezki = new LimitSciezek();
        internal static readonly LimitPasow Pasy = new LimitPasow();

        internal static void Zastosuj()
        {
            // Pasy i jednostki ścieżek: TM:PE ma własne tablice na 262 144 (pasy, kolejka ścieżek). W pełnym trybie łatka je
            // powiększa razem z grą; bez łatki zostawiamy oba limity na wartości gry, żeby TM:PE nie wyszedł poza swoje tablice.
            bool tmpeBezLatki = !Gra.Przerobiona && Latki.WlaczonyZestaw("TrafficManager");
            if (tmpeBezLatki)
            {
                foreach (var nazwa in new[] { "pasy", "sciezki" })
                {
                    string uwaga = Jezyk.T("uwaga_mod", Jezyk.T(nazwa), "TrafficManager");
                    if (!Siatka.Uwagi.Contains(uwaga)) Siatka.Uwagi.Add(uwaga);
                    Log.Info(uwaga);
                }
            }
            else
            {
                Pasy.Zastosuj();
                Sciezki.Zastosuj();
            }
            Mieszkancy.Zastosuj();
            Jednostki.Zastosuj();

            Latki.Zaloz(typeof(CitizenManager.Data), "Deserialize", typeof(DuzeLimity), nameof(PrzedMieszkancami), nameof(PoMieszkancach));
            Latki.Zaloz(typeof(PathManager.Data), "Deserialize", typeof(DuzeLimity), nameof(PrzedSciezkami), nameof(PoSciezkach));
            Latki.Zaloz(typeof(NetManager.Data), "Deserialize", typeof(DuzeLimity), nameof(PrzedSiecia), nameof(PoSieci));
            Latki.Zaloz(typeof(LoadingManager), "LoadLevelComplete", typeof(DuzeLimity), nameof(UstawZnaczniki), null);
            ZgodnoscMore.Zastosuj();
        }

        internal static void PowiekszWszystko()
        {
            if (Singleton<CitizenManager>.exists)
            {
                if (Mieszkancy.Aktywny) Mieszkancy.Powieksz();
                if (Jednostki.Aktywny) Jednostki.Powieksz();
            }
            if (Singleton<PathManager>.exists && Sciezki.Aktywny) Sciezki.Powieksz();
            if (Singleton<NetManager>.exists && Pasy.Aktywny) Pasy.Powieksz();
        }

        private static void PrzedMieszkancami() { Mieszkancy.PrzedWczytaniem(); Jednostki.PrzedWczytaniem(); }
        private static void PoMieszkancach() { Mieszkancy.PoWczytaniu(); Jednostki.PoWczytaniu(); }
        private static void PrzedSciezkami() => Sciezki.PrzedWczytaniem();
        private static void PoSciezkach() => Sciezki.PoWczytaniu();
        private static void PrzedSiecia() => Pasy.PrzedWczytaniem();
        private static void PoSieci() => Pasy.PoWczytaniu();

        internal static void PoAwakePathFind(PathFind __instance)
        {
            if (Pasy.Aktywny) Pasy.PowiekszPathFind(__instance);
        }

        private static void UstawZnaczniki()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                Mieszkancy.UstawZnacznik();
                Jednostki.UstawZnacznik();
                Sciezki.UstawZnacznik();
                Pasy.UstawZnacznik();
            }
        }
    }
}
