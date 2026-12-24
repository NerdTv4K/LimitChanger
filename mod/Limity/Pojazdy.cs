using System.Collections.Generic;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // Pojazdy w ruchu 16 384 i zaparkowane 32 768 → 65 536 (bez łatki; format zapisu zgodny z modem More Vehicles)
    // albo → 262 144 (z łatką PatchLoadera, numery uint; znacznik „Pojazdy 262144”).
    // Bez łatki gracz może podnieść każdą z dwóch tablic osobno (Wybor: „pojazdy”, „zaparkowane”) – to osobne tablice
    // z osobnymi limitami gry. Rozmiar każdej zapisujemy w osobnym znaczniku (true = 65 536, false = limit gry).
    internal static class Pojazdy
    {
        internal static readonly uint Maks = Gra.Przerobiona ? Gra.LimitPrzerobionej : 65536u;
        private const uint VanillaPojazdy = 16384u, VanillaZaparkowane = 32768u;
        internal const string KluczStarego = "User/More Vehicles";
        internal const string KluczW = "User/Limity Bez Granic/Pojazdy 65536";
        internal const string KluczZ = "User/Limity Bez Granic/Zaparkowane 65536";
        private static readonly string KluczDuzego = "User/Limity Bez Granic/Pojazdy " + Gra.LimitPrzerobionej;

        internal static bool Aktywny;
        private static bool wRuchu, zaparkowane;

        internal static void Zastosuj()
        {
            if (Latki.WlaczonyMod("More Vehicles"))
            {
                Log.Info("Pojazdy: włączony jest More Vehicles – ten limit zostawiam jemu.");
                // Znaczniki rozmiarów i tak aktualne – inaczej stare znaczniki z naszego moda myliłyby późniejszy odczyt.
                Latki.Harmony.Patch(AccessTools.Method(typeof(LoadingManager), "LoadLevelComplete"),
                    prefix: new HarmonyMethod(typeof(Pojazdy), nameof(UstawZnacznik)));
                return;
            }
            wRuchu = Wybor.Wlaczony("pojazdy");
            zaparkowane = Wybor.Wlaczony("zaparkowane");
            if (!wRuchu) Wybor.Uwaga("pojazdy");
            if (!zaparkowane) Wybor.Uwaga("zaparkowane");
            // Odczyt zapisów i znaczniki – zawsze (także gdy oba limity wyłączone: zapis musi znać rozmiary tablic).
            Latki.Harmony.Patch(AccessTools.Method(typeof(VehicleManager.Data), "Deserialize"),
                prefix: new HarmonyMethod(typeof(Pojazdy), nameof(PrzedWczytaniem)),
                postfix: new HarmonyMethod(typeof(Pojazdy), nameof(Powieksz)));
            Latki.Harmony.Patch(AccessTools.Method(typeof(LoadingManager), "LoadLevelComplete"),
                prefix: new HarmonyMethod(typeof(Pojazdy), nameof(UstawZnacznik)));
            if (!wRuchu && !zaparkowane) return;

            int m = (int)Maks;
            if (wRuchu)
            {
                Latki.ZamienStale(Latki.Metoda(typeof(VehicleManager), "SimulationStepImpl"), 16384, m, 1024, m >> 4);
                Latki.ZamienStale(Latki.Metoda(typeof(Vehicle), "GetTargetFrame"), 16384, m);
                Latki.ZamienStale(Latki.Metoda(typeof(ResidentAI), "DoRandomMove"), 16384, m);
                Latki.ZamienStale(Latki.Metoda(typeof(TouristAI), "DoRandomMove"), 16384, m);
                Latki.ZamienStale(Latki.Metoda(typeof(OutsideConnectionAI), "DummyTrafficProbability"), 16384, m);
                Latki.ZamienStale(Latki.Metoda(typeof(PathVisualizer), "AddPathsImpl"), 16384, m);
                foreach (string nazwa in new[] { "GetNearestVehicle", "GetRandomVehicle", "GetVehicleWithName" })
                    Latki.ZamienStale(Latki.Metoda(typeof(CinematicCameraController), nazwa), 16384, m);
            }
            if (wRuchu) ShortLoops.Apply(ShortLoops.Vehicles());
            if (wRuchu && zaparkowane) Latki.ZamienStale(Latki.Metoda(typeof(VehicleManager), "UpdateData"), 16384, m, 32768, m);
            else if (wRuchu) Latki.ZamienStale(Latki.Metoda(typeof(VehicleManager), "UpdateData"), 16384, m);
            else Latki.ZamienStale(Latki.Metoda(typeof(VehicleManager), "UpdateData"), 32768, m);

            Aktywny = true;
            Log.Info("Pojazdy: w ruchu " + (wRuchu ? Maks : VanillaPojazdy) + ", zaparkowane " + (zaparkowane ? Maks : VanillaZaparkowane) + ".");
        }

        // Rozmiar tablic w czytanym zapisie: 262 144 (pełny tryb), osobne znaczniki każdej tablicy (od 1.0.19),
        // 65 536 obu (More Vehicles / starsze wersje naszego moda) albo limity gry.
        private static void PrzedWczytaniem()
        {
            Gra.SprawdzZapis();
            var vm = Singleton<VehicleManager>.instance;
            var d = Singleton<SimulationManager>.instance?.m_metaData?.m_modOverride;
            uint p, z;
            if (Latki.Znacznik(KluczDuzego))
            {
                p = z = Gra.LimitPrzerobionej;
                if (!Gra.Przerobiona) Log.Blad("Pojazdy: zapis ma " + p + " pojazdów – do jego odczytu potrzebna jest łatka PatchLoadera.");
            }
            else if (d != null && (d.ContainsKey(KluczW) || d.ContainsKey(KluczZ)))
            {
                p = Latki.Znacznik(KluczW) ? 65536u : VanillaPojazdy;
                z = Latki.Znacznik(KluczZ) ? 65536u : VanillaZaparkowane;
            }
            else if (Latki.ZapisRozszerzony(KluczStarego)) p = z = 65536u;
            else { p = VanillaPojazdy; z = VanillaZaparkowane; }
            if (vm.m_vehicles.m_size != p) vm.m_vehicles = new Array16<Vehicle>(p);
            if (vm.m_parkedVehicles.m_size != z) vm.m_parkedVehicles = new Array16<VehicleParked>(z);
            var t = Traverse.Create(vm);
            t.Field("m_updatedParked").SetValue(new ulong[z >> 6]);
        }

        internal static void Powieksz()
        {
            var vm = Singleton<VehicleManager>.instance;
            var t = Traverse.Create(vm);
            if (wRuchu)
            {
                vm.m_vehicles = Tablice.Powieksz(vm.m_vehicles, Maks, v => v.m_flags != 0);
                t.Field("m_renderBuffer").SetValue(Tablice.Powieksz(t.Field("m_renderBuffer").GetValue<ulong[]>(), (int)(Maks >> 6)));
                t.Field("m_renderBuffer2").SetValue(Tablice.Powieksz(t.Field("m_renderBuffer2").GetValue<ulong[]>(), (int)(Maks >> 6)));
            }
            if (zaparkowane)
            {
                vm.m_parkedVehicles = Tablice.Powieksz(vm.m_parkedVehicles, Maks, p => p.m_flags != 0);
                t.Field("m_updatedParked").SetValue(Tablice.Powieksz(t.Field("m_updatedParked").GetValue<ulong[]>(), (int)(Maks >> 6)));
            }
        }

        // Znaczniki zapisu wg faktycznych rozmiarów tablic (ustawiane po wczytaniu/utworzeniu miasta – rozmiary się
        // potem nie zmieniają). Znacznik More Vehicles tylko przy obu tablicach 65 536 (tak go czyta tamten mod).
        private static void UstawZnacznik()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            var vm = Singleton<VehicleManager>.instance;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                var o = dane.m_modOverride;
                if (Gra.Przerobiona)
                {
                    if (vm.m_vehicles.m_size > 65536u) o[KluczDuzego] = true;
                    else o.Remove(KluczDuzego);
                    o.Remove(KluczStarego); o.Remove(KluczW); o.Remove(KluczZ);
                    return;
                }
                bool w = vm.m_vehicles.m_size >= 65536u, z = vm.m_parkedVehicles.m_size >= 65536u;
                o[KluczW] = w;
                o[KluczZ] = z;
                if (w && z) o[KluczStarego] = true;
                else o.Remove(KluczStarego);
            }
        }
    }
}
