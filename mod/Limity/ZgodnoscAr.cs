using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace LimityBezGranic
{
    // Adaptive Roads: skrypty dróg zapisane w assetach (skompilowane DLL) AR ładuje w trakcie gry przez
    // ScriptCompiler.AddAssembly(byte[]) – łatka PatchLoadera ich nie widzi. Były budowane na nieprzerobionym AR
    // (numery ushort), a przerobiony AR ma uint → „MissingMethodException: KianCommons.NetUtil.GetHeadNode” przy
    // każdym warunku skryptu (GitHub #2). Przed wczytaniem przestawiamy odwołania skryptu na wersje uint
    // (PrzerobkaModu.PrzerobSkrypt w łatce LimityBezGranic.Patch, która ma Mono.Cecil).
    internal static class ZgodnoscAr
    {
        private static bool zalatane;
        private static MethodInfo przerob;
        private static Assembly ar;

        internal static void Zastosuj()
        {
            if (zalatane || !Gra.Przerobiona) return;
            ar = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "AdaptiveRoads");
            var sc = ar?.GetType("AdaptiveRoads.CustomScript.ScriptCompiler", false);
            var dodaj = sc?.GetMethod("AddAssembly", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(byte[]) }, null);
            if (dodaj == null) return;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!z.GetName().Name.StartsWith("LimityBezGranic.Patch")) continue;
                przerob = z.GetType("PrzerobkaModu", false)?.GetMethod("PrzerobSkrypt", BindingFlags.Static | BindingFlags.Public);
                if (przerob != null) break;
            }
            if (przerob == null) { Log.Blad("Adaptive Roads: brak łatki LimityBezGranic.Patch – skrypty dróg zostają bez zmian."); return; }
            zalatane = true;
            Latki.Harmony.Patch(dodaj, prefix: new HarmonyMethod(typeof(ZgodnoscAr), nameof(Przed)));
            Log.Info("Adaptive Roads: skrypty dróg z assetów dopasowywane do numerów uint.");
        }

        private static void Przed(ref byte[] __0)
        {
            if (__0 == null) return;
            try
            {
                var raport = new List<string>();
                var nowe = (byte[])przerob.Invoke(null, new object[] { __0, ar, raport });
                if (nowe == null) return;
                __0 = nowe;
                Log.Info("Adaptive Roads: skrypt drogi dopasowany (" + string.Join(", ", raport.ToArray()) + ").");
            }
            catch (Exception e) { Log.Blad("Adaptive Roads – skrypt drogi: " + (e.InnerException ?? e).Message); }
        }
    }
}
