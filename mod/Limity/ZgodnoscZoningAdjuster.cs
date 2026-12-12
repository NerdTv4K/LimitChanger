using System;
using System.Reflection;
using ColossalFramework;

namespace LimityBezGranic
{
    // 12.12 (GitHub #8, Zoning Adjuster 1.6.2, Workshop 2389414419): w pełnym trybie nie dało się budować dróg –
    // „IndexOutOfRangeException at ZoningAdjuster.SegmentData.NoZoning” przy każdym nowym odcinku.
    // Zoning Adjuster tworzy SegmentData w OnEnabled, czyli zanim LC powiększy tablice gry, a jego tablica flag
    // (_zoneBlockFlags, indeks = numer odcinka) dostaje rozmiar ZoneManager.m_blocks z tamtej chwili (49 152).
    // Odcinki o numerach powyżej tego rozmiaru wywracały narzędzie dróg. Tu poszerzamy tablicę do rozmiaru tablic gry
    // (z zachowaniem zawartości) – przed odczytem zapisu (OnCreated) i jeszcze raz po wczytaniu miasta.
    internal static class ZgodnoscZoningAdjuster
    {
        internal static void Dopasuj()
        {
            Type typ = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "ZoningAdjuster") { typ = z.GetType("ZoningAdjuster.SegmentData", false); break; }
            if (typ == null) return;
            const BindingFlags B = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var inst = typ.GetField("s_instance", B)?.GetValue(null);
            var pole = typ.GetField("_zoneBlockFlags", B);
            if (inst == null || pole == null) return;
            var stara = pole.GetValue(inst) as byte[];
            if (stara == null) return;
            int potrzeba = Math.Max(Singleton<NetManager>.instance.m_segments.m_buffer.Length, Singleton<ZoneManager>.instance.m_blocks.m_buffer.Length);
            if (stara.Length >= potrzeba) return;
            var nowa = new byte[potrzeba];
            Array.Copy(stara, nowa, stara.Length);
            pole.SetValue(inst, nowa);
            Log.Info("Zoning Adjuster: tablica odcinków poszerzona " + stara.Length + " → " + potrzeba + ".");
        }
    }
}
