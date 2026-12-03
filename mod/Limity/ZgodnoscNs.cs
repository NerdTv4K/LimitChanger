using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;

namespace LimityBezGranic
{
    // Network Skins (Continued) tworzy tablice skórek na sztywno: 36 864 segmenty i 32 768 węzłów (limity gry).
    // Po podniesieniu limitów: „Array index is out of range” przy wczytaniu i NullReferenceException w Install.
    // Po utworzeniu menedżera NS dociągamy tablice do rozmiaru tablic gry.
    internal static class ZgodnoscNs
    {
        private static FieldInfo segmenty, wezly;
        private static int sufit = int.MaxValue;

        private static bool zalozone;

        internal static void Zastosuj()
        {
            if (zalozone) { Dopasuj(); return; }
            Assembly ns = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "NetworkSkins") { ns = z; break; }
            if (ns == null) return;
            var typ = ns.GetType("NetworkSkins.Skins.NetworkSkinManager", false);
            if (typ == null) return;
            segmenty = typ.GetField("SegmentSkins", BindingFlags.Static | BindingFlags.Public);
            wezly = typ.GetField("NodeSkins", BindingFlags.Static | BindingFlags.Public);
            var awake = typ.GetMethod("Awake", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (segmenty == null || wezly == null || awake == null) return;

            // Pętle NS po skórkach mają licznik ushort – przy tablicy > 65 535 kręciłyby się bez końca.
            // Jeśli pełny tryb nie poszerzył licznika w DLL NS, zostajemy przy 65 535.
            var po = ns.GetType("NetworkSkins.Skins.Serialization.NetworkSkinDataContainer", false)?
                .GetMethod("AfterDeserialize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            try
            {
                if (po != null)
                    foreach (var l in po.GetMethodBody().LocalVariables)
                        if (l.LocalType == typeof(ushort)) { sufit = 65535; break; }
            }
            catch { sufit = 65535; }

            zalozone = true;
            Latki.Harmony.Patch(awake, postfix: new HarmonyMethod(typeof(ZgodnoscNs), nameof(Dopasuj)));
            Dopasuj();
            Log.Info("Network Skins: tablice skórek dopasowane do limitów" + (sufit < int.MaxValue ? " (maks. " + sufit + ")." : "."));
        }

        internal static void Dopasuj()
        {
            if (segmenty == null) return;
            try
            {
                Powieksz(segmenty, Dlugosc("m_segments"));
                Powieksz(wezly, Dlugosc("m_nodes"));
            }
            catch (Exception e) { Log.Blad("Network Skins: " + e.Message); }
        }

        // Przez refleksję: typ pola (Array16/Array32) zależy od trybu.
        private static int Dlugosc(string pole)
        {
            var nm = Singleton<NetManager>.instance;
            var t = nm == null ? null : typeof(NetManager).GetField(pole)?.GetValue(nm);
            var a = t?.GetType().GetField("m_buffer")?.GetValue(t) as Array;
            return a == null ? 0 : Math.Min(a.Length, sufit);
        }

        private static void Powieksz(FieldInfo pole, int rozmiar)
        {
            var stara = pole.GetValue(null) as Array;
            if (stara == null || rozmiar <= stara.Length) return;
            var nowa = Array.CreateInstance(stara.GetType().GetElementType(), rozmiar);
            Array.Copy(stara, nowa, stara.Length);
            pole.SetValue(null, nowa);
        }
    }
}
