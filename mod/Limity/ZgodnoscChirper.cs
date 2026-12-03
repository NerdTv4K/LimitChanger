using System;
using HarmonyLib;

namespace LimityBezGranic
{
    // Chirper losuje mieszkańca – nadawcę wiadomości (MessageManager.GetRandom*ID). Przy podniesionych limitach zdarzało się
    // „Array index is out of range” w symulacji. Wiadomość jest kosmetyczna: zamiast zatrzymywać symulację błędem
    // zwracamy 0 (wiadomość bez konkretnego nadawcy – tak samo jak w grze, gdy nie ma mieszkańców).
    internal static class ZgodnoscChirper
    {
        private static bool zalozone;
        private static int zgloszone;

        internal static void Zastosuj()
        {
            if (zalozone) return;
            zalozone = true;
            var fin = new HarmonyMethod(typeof(ZgodnoscChirper), nameof(Po));
            foreach (var m in typeof(MessageManager).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                if (m.DeclaringType == typeof(MessageManager) && m.Name.StartsWith("GetRandom") && m.Name.EndsWith("ID") && m.ReturnType == typeof(uint))
                    Latki.Harmony.Patch(m, finalizer: fin);
        }

        // Diagnostyka spójności: budynki → jednostki mieszkańców → mieszkańcy. Liczy numery poza tablicami.
        internal static void Diagnoza()
        {
            try
            {
                var b = ColossalFramework.Singleton<BuildingManager>.instance.m_buildings.m_buffer;
                var cm = ColossalFramework.Singleton<CitizenManager>.instance;
                var u = cm.m_units.m_buffer;
                var c = cm.m_citizens.m_buffer;
                int zleJedn = 0, zleNast = 0, zleMiesz = 0, budZ = 0, przyklad = -1;
                for (int i = 1; i < b.Length; i++)
                {
                    if (b[i].m_flags == Building.Flags.None) continue;
                    uint x = b[i].m_citizenUnits;
                    if (x >= u.Length) { zleJedn++; if (przyklad < 0) przyklad = i; continue; }
                    if (x != 0) budZ++;
                }
                for (int i = 1; i < u.Length; i++)
                {
                    if (u[i].m_flags == CitizenUnit.Flags.None) continue;
                    if (u[i].m_nextUnit >= u.Length) zleNast++;
                    for (int k = 0; k < 5; k++) if (u[i].GetCitizen(k) >= c.Length) { zleMiesz++; break; }
                }
                Log.Info("Diagnoza mieszkańców: budynki " + b.Length + ", jednostki " + u.Length + ", mieszkańcy " + c.Length +
                         " | budynków z jednostkami " + budZ + ", złe m_citizenUnits " + zleJedn + (przyklad > 0 ? " (np. budynek " + przyklad + " → " + b[przyklad].m_citizenUnits + ")" : "") +
                         ", złe m_nextUnit " + zleNast + ", jednostek ze złym numerem mieszkańca " + zleMiesz);
            }
            catch (Exception e) { Log.Blad("Diagnoza mieszkańców: " + e.Message); }
        }

        // Kto łata metody losujące i jakie stałe mają po wszystkich transpilerach.
        internal static void ZrzutKodu()
        {
            foreach (var m in typeof(MessageManager).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (m.DeclaringType != typeof(MessageManager) || !m.Name.StartsWith("GetRandom") || m.ReturnType != typeof(uint)) continue;
                try
                {
                    var info = Harmony.GetPatchInfo(m);
                    var sb = new System.Text.StringBuilder(m.Name + "(" + (m.GetParameters().Length > 0 ? m.GetParameters()[0].ParameterType.Name : "") + ")");
                    if (info != null) foreach (var o in info.Owners) sb.Append(" [" + o + "]");
                    if (info != null) foreach (var t in info.Transpilers) sb.Append(" T:" + t.owner + "/" + t.PatchMethod.DeclaringType?.Name + "." + t.PatchMethod.Name);
                    sb.Append(" | stałe:");
                    foreach (var ci in PatchProcessor.GetCurrentInstructions(m))
                        if (ci.operand is int || ci.operand is sbyte || ci.operand is long) sb.Append(" " + ci.opcode.Name + "=" + ci.operand);
                    sb.Append(" | oryginał:");
                    foreach (var ci in PatchProcessor.GetOriginalInstructions(m))
                        if (ci.operand is int || ci.operand is sbyte) sb.Append(" " + ci.opcode.Name + "=" + ci.operand);
                    sb.Append(" | reguły:");
                    if (Latki.Reguly.TryGetValue(m, out var lr))
                        foreach (var r in lr) sb.Append(" " + r.Skad + "→" + r.Dokad + "/" + r.Gdzie);
                    Log.Info("Zrzut: " + sb);
                }
                catch (Exception e) { Log.Blad("Zrzut " + m.Name + ": " + e.Message); }
            }
        }

        private static Exception Po(Exception __exception, ref uint __result)
        {
            if (__exception is IndexOutOfRangeException)
            {
                __result = 0;
                if (zgloszone == 0) { Diagnoza(); ZrzutKodu(); }
                if (zgloszone++ < 3) Log.Info("Chirper: pominięto błędny numer nadawcy wiadomości (" + __exception.StackTrace?.Split('\n')[0]?.Trim() + ").");
                return null;
            }
            return __exception;
        }
    }
}
