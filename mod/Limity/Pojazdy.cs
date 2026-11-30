using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // Pojazdy 16 384 i zaparkowane 32 768 → 65 536 (bez łatki; format zapisu zgodny z modem More Vehicles)
    // albo → 262 144 (z łatką PatchLoadera, numery uint; znacznik „Pojazdy 262144”).
    internal static class Pojazdy
    {
        internal static readonly uint Maks = Gra.Przerobiona ? Gra.LimitPrzerobionej : 65536u;
        private const uint VanillaPojazdy = 16384u, VanillaZaparkowane = 32768u;
        private const string KluczStarego = "User/More Vehicles";
        private static readonly string KluczDuzego = "User/Limity Bez Granic/Pojazdy " + Gra.LimitPrzerobionej;

        internal static bool Aktywny;

        internal static void Zastosuj()
        {
            if (Latki.WlaczonyMod("More Vehicles"))
            {
                Log.Info("Pojazdy: włączony jest More Vehicles – ten limit zostawiam jemu.");
                return;
            }
            // Znacznik More Vehicles oznacza tablice 65 536 – tylko bez łatki.
            if (!Gra.Przerobiona) Latki.ZnacznikiDoZapisu.Add(KluczStarego);
            Latki.Harmony.Patch(AccessTools.Method(typeof(VehicleManager.Data), "Deserialize"),
                prefix: new HarmonyMethod(typeof(Pojazdy), nameof(PrzedWczytaniem)),
                postfix: new HarmonyMethod(typeof(Pojazdy), nameof(Powieksz)));
            Latki.Harmony.Patch(AccessTools.Method(typeof(LoadingManager), "LoadLevelComplete"),
                prefix: new HarmonyMethod(typeof(Pojazdy), nameof(UstawZnacznik)));

            int m = (int)Maks;
            Latki.ZamienStale(Latki.Metoda(typeof(VehicleManager), "SimulationStepImpl"), 16384, m, 1024, m >> 4);
            Latki.ZamienStale(Latki.Metoda(typeof(VehicleManager), "UpdateData"), 16384, m, 32768, m);
            Latki.ZamienStale(Latki.Metoda(typeof(Vehicle), "GetTargetFrame"), 16384, m);
            Latki.ZamienStale(Latki.Metoda(typeof(ResidentAI), "DoRandomMove"), 16384, m);
            Latki.ZamienStale(Latki.Metoda(typeof(TouristAI), "DoRandomMove"), 16384, m);
            Latki.ZamienStale(Latki.Metoda(typeof(OutsideConnectionAI), "DummyTrafficProbability"), 16384, m);
            Latki.ZamienStale(Latki.Metoda(typeof(PathVisualizer), "AddPathsImpl"), 16384, m);
            foreach (string nazwa in new[] { "GetNearestVehicle", "GetRandomVehicle", "GetVehicleWithName" })
                Latki.ZamienStale(Latki.Metoda(typeof(CinematicCameraController), nazwa), 16384, m);

            Aktywny = true;
            Log.Info("Pojazdy: limit " + Maks + " (zaparkowane " + Maks + ").");
        }

        // Rozmiar tablic w czytanym zapisie: 262 144 (nasz znacznik), 65 536 (More Vehicles / nasz mod bez łatki) albo z gry.
        private static void PrzedWczytaniem()
        {
            Gra.SprawdzZapis();
            var vm = Singleton<VehicleManager>.instance;
            uint pojazdy, zaparkowane;
            if (Latki.Znacznik(KluczDuzego))
            {
                pojazdy = zaparkowane = Gra.LimitPrzerobionej;
                if (!Gra.Przerobiona) Log.Blad("Pojazdy: zapis ma " + pojazdy + " pojazdów – do jego odczytu potrzebna jest łatka PatchLoadera.");
            }
            else if (Latki.ZapisRozszerzony(KluczStarego)) pojazdy = zaparkowane = 65536u;
            else { pojazdy = VanillaPojazdy; zaparkowane = VanillaZaparkowane; }
            if (vm.m_vehicles.m_size != pojazdy) vm.m_vehicles = new Array16<Vehicle>(pojazdy);
            if (vm.m_parkedVehicles.m_size != zaparkowane) vm.m_parkedVehicles = new Array16<VehicleParked>(zaparkowane);
            Traverse.Create(vm).Field("m_updatedParked").SetValue(new ulong[zaparkowane >> 6]);
        }

        internal static void Powieksz()
        {
            var vm = Singleton<VehicleManager>.instance;
            vm.m_vehicles = Tablice.Powieksz(vm.m_vehicles, Maks, v => v.m_flags != 0);
            vm.m_parkedVehicles = Tablice.Powieksz(vm.m_parkedVehicles, Maks, p => p.m_flags != 0);
            var t = Traverse.Create(vm);
            t.Field("m_renderBuffer").SetValue(Tablice.Powieksz(t.Field("m_renderBuffer").GetValue<ulong[]>(), (int)(Maks >> 6)));
            t.Field("m_renderBuffer2").SetValue(Tablice.Powieksz(t.Field("m_renderBuffer2").GetValue<ulong[]>(), (int)(Maks >> 6)));
            t.Field("m_updatedParked").SetValue(Tablice.Powieksz(t.Field("m_updatedParked").GetValue<ulong[]>(), (int)(Maks >> 6)));
        }

        private static void UstawZnacznik()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null || !Gra.Przerobiona) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new System.Collections.Generic.Dictionary<string, bool>();
                if (Singleton<VehicleManager>.instance.m_vehicles.m_size > 65536u) dane.m_modOverride[KluczDuzego] = true;
                else dane.m_modOverride.Remove(KluczDuzego);
                dane.m_modOverride.Remove(KluczStarego);
            }
        }
    }
}
