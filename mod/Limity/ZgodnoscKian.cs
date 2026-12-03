using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace LimityBezGranic
{
    // Mody oparte na KianCommons (Adaptive Roads, Node Controller…) w swoich transpilerach szukają zmiennych lokalnych
    // metod gry po typie: IsStLoc(typeof(ushort), metoda). W pełnym trybie numery segmentów/węzłów w grze są uint,
    // więc nic nie znajdują („InstructionNotFoundException”, np. AsymPavements.PopulateGroupDataPatch).
    // Gdy metoda gry nie ma już żadnej zmiennej ushort, a ma uint – szukamy uint.
    internal static class ZgodnoscKian
    {
        private static readonly HashSet<Assembly> zalatane = new HashSet<Assembly>();
        private static readonly Dictionary<MethodBase, bool> pamiec = new Dictionary<MethodBase, bool>();

        internal static void Zastosuj()
        {
            if (!Gra.Przerobiona) return;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (zalatane.Contains(z)) continue;
                Type t;
                try { t = z.GetType("KianCommons.Patches.TranspilerExtensions", false); } catch { continue; }
                if (t == null) continue;
                zalatane.Add(z);
                int ile = 0;
                foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name != "IsStLoc" && m.Name != "IsLdLoc") continue;
                    var p = m.GetParameters();
                    if (p.Length != 3 || p[1].ParameterType != typeof(Type) || !typeof(MethodBase).IsAssignableFrom(p[2].ParameterType)) continue;
                    try
                    {
                        Latki.Harmony.Patch(m, prefix: new HarmonyMethod(typeof(ZgodnoscKian), nameof(Przed)));
                        ile++;
                    }
                    catch (Exception e) { Log.Blad("KianCommons (" + z.GetName().Name + "): " + e.Message); }
                }
                if (ile > 0) Log.Info("KianCommons (" + z.GetName().Name + "): wyszukiwanie zmiennych ushort→uint w pełnym trybie.");
            }
        }

        private static void Przed(ref Type __1, MethodBase __2)
        {
            if (__1 != typeof(ushort) || __2 == null || __2.DeclaringType == null) return;
            if (__2.DeclaringType.Assembly != typeof(NetNode).Assembly) return;
            bool zamien;
            lock (pamiec)
            {
                if (!pamiec.TryGetValue(__2, out zamien))
                {
                    zamien = false;
                    try
                    {
                        bool maUshort = false, maUint = false;
                        foreach (var l in __2.GetMethodBody().LocalVariables)
                        {
                            if (l.LocalType == typeof(ushort)) maUshort = true;
                            else if (l.LocalType == typeof(uint)) maUint = true;
                        }
                        zamien = !maUshort && maUint;
                    }
                    catch { }
                    pamiec[__2] = zamien;
                }
            }
            if (zamien) __1 = typeof(uint);
        }
    }
}
