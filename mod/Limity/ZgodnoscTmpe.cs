using System;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework;

namespace LimityBezGranic
{
    // TM:PE ma własne tablice „rozszerzeń” obiektów (pojazdy, mieszkańcy, postacie w ruchu, prędkości pasów), których
    // rozmiar bierze z tablic gry W CHWILI utworzenia swojego menedżera. Gdy TM:PE utworzy menedżer wcześniej niż my
    // powiększymy tablice gry (zależy od kolejności modów / dostępu z menu), jego tablice zostają małe →
    // „Array index is out of range” w symulacji i „error while loading saved data”. Tu dociągamy je do rozmiaru gry.
    internal static class ZgodnoscTmpe
    {
        internal static void Dopasuj()
        {
            Assembly tmpe = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "TrafficManager") { tmpe = z; break; }
            if (tmpe == null) return;
            try
            {
                int ile = 0;
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.ExtVehicleManager", "ExtVehicles", Dlugosc(Singleton<VehicleManager>.instance, "m_vehicles"));
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.ExtCitizenInstanceManager", "ExtInstances", Dlugosc(Singleton<CitizenManager>.instance, "m_instances"));
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.ExtCitizenManager", "ExtCitizens", Dlugosc(Singleton<CitizenManager>.instance, "m_citizens"));
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.SpeedLimitManager", "cachedLaneSpeedLimits_", Dlugosc(Singleton<NetManager>.instance, "m_lanes"));
                // Mapy bitowe „zmienionych” odcinków/węzłów (1 bit na obiekt, rozmiar wpisany na sztywno: 36864/64, 32768/64).
                int odc = (Dlugosc(Singleton<NetManager>.instance, "m_segments") + 63) / 64;
                int wez = (Dlugosc(Singleton<NetManager>.instance, "m_nodes") + 63) / 64;
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.GeometryManager", "updatedSegmentBuckets", odc);
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.GeometryManager", "updatedNodeBuckets", wez);
                ile += Powieksz(tmpe, "TrafficManager.Manager.Impl.RoutingManager", "updatedSegmentBuckets", odc);
                ile += OdswiezSciezki(tmpe);
                if (ile > 0) Log.Info("TM:PE: dopasowano " + ile + " tablic do limitów gry.");
            }
            catch (Exception e)
            {
                Log.Blad("TM:PE: nie udało się dopasować tablic: " + e.Message);
            }
        }

        // Po wczytaniu gry – druga kontrola (zapis mógł zmienić rozmiar ścieżek po OnCreated).
        internal static void PoWczytaniu()
        {
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "TrafficManager")
                {
                    try { if (OdswiezSciezki(z) > 0) Log.Info("TM:PE: odświeżono tablicę ścieżek po wczytaniu."); }
                    catch (Exception e) { Log.Blad("TM:PE: ścieżki: " + e.Message); }
                    return;
                }
        }

        // TM:PE podmienia PathManager na własny CustomPathManager, który ma KOPIĘ odwołania do tablicy ścieżek (m_pathUnits),
        // a jego watki wyszukiwania tras (CustomPathFind.pathUnits_) – kolejną. Gdy powiększymy tablicę ścieżek gry, watki
        // TM:PE pracują na starej, małej → „Array index is out of range” w PathFindThread. TM:PE ma do tego własną metodę
        // UpdatePathUnitsReference (podmienia wszystkie odwołania i kolejkę) – wywołujemy ją z największą tablicą.
        private static int OdswiezSciezki(Assembly tmpe)
        {
            var typ = tmpe.GetType("TrafficManager.Custom.PathFinding.CustomPathManager", false);
            if (typ == null) return 0;
            const BindingFlags W = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var inst = typ.GetField("_instance", W)?.GetValue(null) as PathManager;
            var metoda = typ.GetMethod("UpdatePathUnitsReference", W);
            if (inst == null || metoda == null) return 0;
            Array32<PathUnit> naj = null;
            foreach (var kand in new[] { Singleton<PathManager>.instance, inst, typ.GetField("stockPathManager_", W)?.GetValue(inst) as PathManager })
                if (kand != null && kand.m_pathUnits != null && (naj == null || kand.m_pathUnits.m_size > naj.m_size)) naj = kand.m_pathUnits;
            if (naj == null) return 0;
            bool zgodne = inst.m_pathUnits == naj;
            var watki = typ.GetField("_replacementPathFinds", W)?.GetValue(inst) as Array;
            var poleW = tmpe.GetType("TrafficManager.Custom.PathFinding.CustomPathFind", false)?.GetField("pathUnits_", W);
            if (watki != null && poleW != null)
                foreach (var w in watki) if (w != null && poleW.GetValue(w) != naj) zgodne = false;
            if (zgodne) return 0;
            metoda.Invoke(inst, new object[] { naj });
            Log.Info("TM:PE: ścieżki (CustomPathManager i watki tras) → " + naj.m_size);
            return 1;
        }

        // Długość bufora tablicy gry (Array16/Array32 – przez refleksję, bo typ pola zależy od trybu).
        private static int Dlugosc(object manager, string pole)
        {
            if (manager == null) return 0;
            var tablica = manager.GetType().GetField(pole, BindingFlags.Instance | BindingFlags.Public)?.GetValue(manager);
            var bufor = tablica?.GetType().GetField("m_buffer")?.GetValue(tablica) as Array;
            return bufor?.Length ?? 0;
        }

        private static int Powieksz(Assembly tmpe, string nazwaTypu, string nazwaPola, int rozmiar)
        {
            if (rozmiar <= 0) return 0;
            var typ = tmpe.GetType(nazwaTypu, false);
            if (typ == null) return 0;
            const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            // Instancję bierzemy tylko, jeśli już istnieje – sami jej nie tworzymy (pole statyczne, bez wywołania gettera).
            object inst = null;
            foreach (var f in typ.GetFields(S))
                if (f.FieldType == typ) { inst = f.GetValue(null); if (inst != null) break; }
            if (inst == null) return 0;
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            // Pole zwykłe albo ukryte pole auto-właściwości (np. „public ExtVehicle[] ExtVehicles { get; }”).
            var pole = typ.GetField(nazwaPola, I) ?? typ.GetField("<" + nazwaPola + ">k__BackingField", I);
            var stara = pole?.GetValue(inst) as Array;
            if (stara == null || stara.Length >= rozmiar) return 0;

            var elem = stara.GetType().GetElementType();
            var nowa = Array.CreateInstance(elem, rozmiar);
            Array.Copy(stara, nowa, stara.Length);
            // Elementy z numerem (ExtVehicle(id), ExtCitizen(id)…) – konstruktor z jednym parametrem liczbowym.
            ConstructorInfo ctor = null;
            if (!elem.IsPrimitive)
                foreach (var c in elem.GetConstructors())
                {
                    var p = c.GetParameters();
                    if (p.Length == 1 && (p[0].ParameterType == typeof(uint) || p[0].ParameterType == typeof(ushort) || p[0].ParameterType == typeof(int))) { ctor = c; break; }
                }
            if (ctor != null && !WypelnijIndeksy(nowa, stara.Length, ctor))
            {
                var pt = ctor.GetParameters()[0].ParameterType;
                var arg = new object[1];
                for (int i = stara.Length; i < rozmiar; i++)
                {
                    arg[0] = pt == typeof(uint) ? (object)(uint)i : pt == typeof(ushort) ? (object)unchecked((ushort)i) : i;
                    nowa.SetValue(ctor.Invoke(arg), i);
                }
            }
            pole.SetValue(inst, nowa);
            Log.Info("TM:PE: " + typ.Name + "." + nazwaPola + " " + stara.Length + " → " + rozmiar);
            return 1;
        }

        // Odpowiednik tablica[i] = new T(i) bez pakowania argumentu i wyniku dla każdego elementu.
        // Tworzymy pętlę raz na powiększenie tablicy, bez przechowywania typów obcego moda w pamięci podręcznej.
        internal static bool WypelnijIndeksy(Array tablica, int od, ConstructorInfo ctor)
        {
            var typ = ctor.DeclaringType;
            if (!ctor.IsPublic || ctor.IsStatic || !typ.IsValueType || !typ.IsVisible ||
                typ.ContainsGenericParameters || tablica.GetType() != typ.MakeArrayType()) return false;
            var parametry = ctor.GetParameters();
            if (parametry.Length != 1) return false;
            var id = parametry[0].ParameterType;
            if (id != typeof(uint) && id != typeof(int) && id != typeof(ushort)) return false;

            Action<Array, int, int> wypelnij;
            try
            {
                var metoda = new DynamicMethod("WypelnijIndeksy", typeof(void),
                    new[] { typeof(Array), typeof(int), typeof(int) }, typeof(ZgodnoscTmpe).Module, false);
                var il = metoda.GetILGenerator();
                il.DeclareLocal(tablica.GetType());
                il.DeclareLocal(typeof(int));
                var petla = il.DefineLabel();
                var warunek = il.DefineLabel();
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Castclass, tablica.GetType());
                il.Emit(OpCodes.Stloc_0);
                il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Stloc_1);
                il.Emit(OpCodes.Br, warunek);

                il.MarkLabel(petla);
                il.Emit(OpCodes.Ldloc_0);
                il.Emit(OpCodes.Ldloc_1);
                il.Emit(OpCodes.Ldloc_1);
                if (id == typeof(ushort)) il.Emit(OpCodes.Conv_U2);
                il.Emit(OpCodes.Newobj, ctor);
                il.Emit(OpCodes.Stelem, typ);
                il.Emit(OpCodes.Ldloc_1);
                il.Emit(OpCodes.Ldc_I4_1);
                il.Emit(OpCodes.Add);
                il.Emit(OpCodes.Stloc_1);

                il.MarkLabel(warunek);
                il.Emit(OpCodes.Ldloc_1);
                il.Emit(OpCodes.Ldarg_2);
                il.Emit(OpCodes.Blt, petla);
                il.Emit(OpCodes.Ret);
                wypelnij = (Action<Array, int, int>)metoda.CreateDelegate(typeof(Action<Array, int, int>));
                wypelnij(tablica, 0, 0); // Sprawdź JIT na pustym zakresie, bez wywołania konstruktora.
            }
            catch (Exception) { return false; } // Pozostaje dotychczasowa ścieżka przez refleksję.

            // Błąd konstruktora ma przerwać powiększanie. Nie uruchamiaj go drugi raz przez refleksję.
            wypelnij(tablica, od, tablica.Length);
            return true;
        }
    }
}
