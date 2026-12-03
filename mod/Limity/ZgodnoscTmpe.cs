using System;
using System.Reflection;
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
                if (ile > 0) Log.Info("TM:PE: dopasowano " + ile + " tablic do limitów gry.");
            }
            catch (Exception e)
            {
                Log.Blad("TM:PE: nie udało się dopasować tablic: " + e.Message);
            }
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
            var pole = typ.GetField(nazwaPola, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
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
            if (ctor != null)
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
    }
}
