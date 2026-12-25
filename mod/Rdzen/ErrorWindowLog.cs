using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using HarmonyLib;

namespace LimityBezGranic
{
    // The game's error window (UIView.ForwardException) is often fed by mods that catch an exception and never write it to
    // output_log, e.g. Healkit's "An exception occured during VehicleAI simulation step". A log without the stack is useless,
    // so the full text goes to output_log: once per kind of error (type + place in the code, not the message, which
    // usually holds an object number). The window itself works as before.
    internal static class ErrorWindowLog
    {
        internal const int MaxKinds = 30;
        private static readonly HashSet<string> seen = new HashSet<string>();
        private static bool applied;

        internal static void Apply()
        {
            if (applied) return;
            applied = true;
            Latki.Harmony.Patch(AccessTools.Method(typeof(UIView), nameof(UIView.ForwardException), new[] { typeof(Exception) }),
                prefix: new HarmonyMethod(typeof(ErrorWindowLog), nameof(Before)));
        }

        // Called from both the main and the simulation thread. Must never throw: the caller is already handling an error.
        private static void Before(Exception __0)
        {
            try
            {
                if (__0 == null) return;
                bool last;
                lock (seen)
                {
                    if (seen.Count >= MaxKinds || !seen.Add(Kind(__0))) return;
                    last = seen.Count == MaxKinds;
                }
                Log.Info("Error window (each kind is written once): " + __0 + (last ? "\n(further kinds are not written)" : ""));
            }
            catch { }
        }

        private static string Kind(Exception e)
        {
            var root = e;
            while (root.InnerException != null) root = root.InnerException;
            string stack = root.StackTrace ?? e.StackTrace;
            // Without any stack only the message can tell errors apart.
            return root.GetType().FullName + "|" + (string.IsNullOrEmpty(stack) ? root.Message : stack);
        }
    }
}
