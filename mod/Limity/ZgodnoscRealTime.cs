using System;
using System.Reflection;
using HarmonyLib;

namespace LimityBezGranic
{
    // Real Time: w konstruktorze RealTimeBuildingAI tworzy 4 zbiory HashSet<ushort> (z listy 0..99, od razu czyszczone)
    // i wstawia je do pola, które po przeróbce ma typ HashSet<uint>[] → ArrayTypeMismatchException i Real Time nie startuje
    // („The Mod … RealTime.dll has caused an error” po wczytaniu miasta). Gdy to wystąpi, tworzymy puste zbiory właściwego
    // typu – dokładnie taki stan, jaki konstruktor ustawia na końcu (Clear()).
    internal static class ZgodnoscRealTime
    {
        private static bool zalozone;

        internal static void Zastosuj()
        {
            if (zalozone || !Gra.Przerobiona) return;
            Assembly rt = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "RealTime") { rt = z; break; }
            var typ = rt?.GetType("RealTime.CustomAI.RealTimeBuildingAI", false);
            if (typ == null) return;
            zalozone = true;
            var fin = new HarmonyMethod(typeof(ZgodnoscRealTime), nameof(Po));
            foreach (var c in typ.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                Latki.Harmony.Patch(c, finalizer: fin);
            Log.Info("Real Time: zgodność konstruktora RealTimeBuildingAI włączona.");
        }

        private static Exception Po(Exception __exception, object __instance)
        {
            if (!(__exception is ArrayTypeMismatchException) || __instance == null) return __exception;
            try
            {
                var pole = __instance.GetType().GetField("buildingsInConstruction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (pole == null || !pole.FieldType.IsArray) return __exception;
                var elem = pole.FieldType.GetElementType();
                var tab = Array.CreateInstance(elem, 4);
                for (int i = 0; i < tab.Length; i++) tab.SetValue(Activator.CreateInstance(elem), i);
                pole.SetValue(__instance, tab);
                Log.Info("Real Time: utworzono zbiory budów typu " + elem.Name + " (zgodność z pełnym trybem).");
                return null;
            }
            catch (Exception e)
            {
                Log.Blad("Real Time: " + e.Message);
                return __exception;
            }
        }
    }
}
