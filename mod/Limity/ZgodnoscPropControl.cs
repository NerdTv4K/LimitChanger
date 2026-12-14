using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // 14.12 (GitHub #11, 1.0.31): Prop Control (CalculateElevation) w PropInstance.AfterTerrainUpdated pyta
    // Singleton<ToolController>.instance. Przy wczytywaniu (zwłaszcza nowej mapy, np. Echo Bay) dzieje się to w wątku
    // symulacji (LoadSimulationData → TerrainManager.UpdateData), zanim scena gry z ToolControllerem jest gotowa – wtedy
    // Singleton woła FindObjectOfType, a jak nic nie znajdzie, tworzy nowy GameObject. Unity nie pozwala na to poza
    // głównym wątkiem: gra wywraca się natywnie („Crash!!!”, FindObjectsOfType w stosie). Gdy ToolControllera jeszcze nie ma,
    // żadne narzędzie nie jest aktywne (więc nie TerrainTool) – liczymy wynik tak jak Prop Control, ale bez sięgania po singleton.
    internal static class ZgodnoscPropControl
    {
        private static bool zalozone;
        private static FieldInfo poleNaTerenie, poleNadZiemia;

        internal static void Zastosuj()
        {
            if (zalozone) return;
            Type typ = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (z.GetName().Name != "PropControl") continue;
                typ = z.GetType("PropControl.Patches.PropInstancePatches", false);
                if (typ != null) break;
            }
            if (typ == null) return;
            const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var metoda = typ.GetMethod("CalculateElevation", S, null, new[] { typeof(ushort), typeof(ushort) }, null);
            poleNaTerenie = typ.GetField("s_updateOnTerrain", S);
            poleNadZiemia = typ.GetField("s_keepAboveGround", S);
            if (metoda == null || metoda.ReturnType != typeof(ushort) || poleNaTerenie == null || poleNadZiemia == null)
            {
                Log.Info("Prop Control: nie znaleziono CalculateElevation – zabezpieczenie wczytywania pominięte.");
                return;
            }
            zalozone = true;
            Latki.Harmony.Patch(metoda, prefix: new HarmonyMethod(typeof(ZgodnoscPropControl), nameof(Przed)));
            Log.Info("Prop Control: wysokość propów przy wczytywaniu liczona bez szukania ToolControllera z wątku symulacji.");
        }

        private static bool Przed(ushort terrainY, ushort propY, ref ushort __result)
        {
            if (Singleton<ToolController>.exists) return true;
            try
            {
                bool naTerenie = (bool)poleNaTerenie.GetValue(null), nadZiemia = (bool)poleNadZiemia.GetValue(null);
                if (naTerenie || propY == 0) __result = propY; // bez ToolControllera nie ma aktywnego TerrainTool
                else __result = nadZiemia ? Math.Max(terrainY, propY) : propY;
                return false;
            }
            catch { return true; }
        }
    }
}
