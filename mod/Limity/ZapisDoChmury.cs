using System;
using System.Reflection;
using ColossalFramework.PlatformServices;
using HarmonyLib;

namespace LimityBezGranic
{
    // Zapis do Steam Cloud: gra wysyła duży blok (całe dane miasta) JEDNYM wywołaniem WriteStreamWrite, a Steam przyjmuje
    // najwyżej 100 MB na jedno wywołanie. Z podniesionymi limitami dane dużego miasta przekraczają 100 MB → „An error occurred
    // while packaging to the save file” przy zapisie do chmury (lokalnie działa). Sprawdzone na Steamie: 120 MB jednym
    // kawałkiem – błąd, 120/190/210 MB w kawałkach po 32 MB – OK. Dzielimy więc duże zapisy na kawałki po 32 MB.
    internal static class ZapisDoChmury
    {
        const int Kawalek = 32 << 20;
        static FieldInfo fUchwyt, fStart;
        static MethodInfo mOproznij;

        internal static void Zastosuj()
        {
            try
            {
                var t = typeof(CloudStream);
                var cel = AccessTools.Method(t, "WriteInternal", new[] { typeof(byte[]), typeof(int), typeof(int) });
                fUchwyt = AccessTools.Field(t, "m_Handle");
                fStart = AccessTools.Field(t, "m_BufferStart");
                mOproznij = AccessTools.Method(t, "FlushBuffer");
                if (cel == null || fUchwyt == null || fStart == null || mOproznij == null)
                {
                    Log.Blad("Zapis do chmury: nie znaleziono CloudStream.WriteInternal – bez poprawki.");
                    return;
                }
                Latki.Harmony.Patch(cel, prefix: new HarmonyMethod(typeof(ZapisDoChmury), nameof(Prefiks)));
            }
            catch (Exception e) { Log.Blad("Zapis do chmury: " + e.Message); }
        }

        static bool Prefiks(CloudStream __instance, byte[] buffer, int offset, int count)
        {
            if (count <= Kawalek) return true; // małe zapisy – bez zmian (bufor gry)
            try { mOproznij.Invoke(__instance, null); }
            catch (TargetInvocationException e) { throw e.InnerException; }
            var uchwyt = (UGCHandle)fUchwyt.GetValue(__instance);
            int poz = offset, zostalo = count;
            while (zostalo > 0)
            {
                int n = Math.Min(zostalo, Kawalek);
                if (!PlatformService.cloud.WriteStreamWrite(uchwyt, buffer, poz, n))
                    throw new PlatformServiceIOException("error writing to stream");
                poz += n;
                zostalo -= n;
            }
            fStart.SetValue(__instance, (long)fStart.GetValue(__instance) + count);
            return false;
        }
    }
}
