using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using ColossalFramework.UI;
using LimityBezGranic;

// Discord, war4sure: Healkit shows "An exception occured during VehicleAI simulation step" through UIView.ForwardException
// and output_log stays empty. The game's real method is called here, first as it is, then with our patch.
internal static class ErrorWindowTest
{
    [MethodImpl(MethodImplOptions.NoInlining)] private static void VehicleTable(int id) { var t = new int[16384]; t[id] = 1; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static void OtherTable(int id) { var t = new int[16384]; t[id] = 1; }

    // As in HealkitMod.Patches.VehicleManagerPatch: a new exception around the caught one.
    private static void Show(int id, Action<int> step)
    {
        try { step(id); }
        catch (Exception e) { UIView.ForwardException(new Exception("An exception occured during VehicleAI simulation step.\nAI type: BusAI\nVehicle ID: " + id, e)); }
    }

    internal static void Run(Action<string> fail)
    {
        Console.WriteLine();
        Console.WriteLine("[14] Error window: full text in output_log, once per kind");
        var log = new List<string>(); var before = Log.Zbieracz;
        Log.Zbieracz = (t, b) => log.Add(t);
        try
        {
            Show(247030, VehicleTable);
            Console.WriteLine("  the game alone: " + log.Count + " lines in the log");
            if (log.Count != 0) fail("Error window: the test does not reproduce the report");
            ErrorWindowLog.Apply();
            for (int id = 246662; id < 246762; id++) Show(id, VehicleTable);
            Show(90364, OtherTable);
            Console.WriteLine("  with the patch: 101 windows of 2 kinds -> " + log.Count + " entries");
            if (log.Count != 2) fail("Error window: expected 2 entries, got " + log.Count);
            if (!log.Any(l => l.Contains("246662") && l.Contains("IndexOutOfRangeException") && l.Contains("VehicleTable"))) fail("Error window: the entry has no stack: " + log.FirstOrDefault());
            for (int k = 0; k < 100; k++) UIView.ForwardException(new Exception("no stack " + k));
            UIView.ForwardException(null);
            if (log.Count != ErrorWindowLog.MaxKinds) fail("Error window: the cap does not work: " + log.Count);
            var queue = (Queue<Exception>)typeof(UIView).GetField("sLastException", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            if (queue.Count != 10) fail("Error window: the window itself no longer gets the error");
        }
        finally { Log.Zbieracz = before; }
    }
}
