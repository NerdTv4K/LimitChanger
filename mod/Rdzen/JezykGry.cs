using System;
using ColossalFramework;
using ColossalFramework.Globalization;
using UnityEngine;

namespace LimityBezGranic
{
    // Niektóre mody (np. Network Skins przez ImageOverlayRenewal) sięgają po LocaleManager przy starcie, zanim gra wczyta
    // ustawienia – gra tworzy go wtedy z domyślnym językiem (angielski) i gracz ma grę po angielsku, choć w opcjach wybrał
    // inny język. W menu głównym porównujemy język z ustawień z wczytanym i w razie różnicy wczytujemy właściwy.
    internal static class JezykGry
    {
        private static GameObject obiekt;

        internal static void Pilnuj()
        {
            if (obiekt != null) return;
            obiekt = new GameObject("LimityBezGranic_JezykGry");
            obiekt.AddComponent<Czekaj>();
            UnityEngine.Object.DontDestroyOnLoad(obiekt);
        }

        private sealed class Czekaj : MonoBehaviour
        {
            private float czas;

            private void Update()
            {
                czas += Time.unscaledDeltaTime;
                if (czas < 3f || ColossalFramework.UI.UIView.GetAView() == null) return;
                if (Singleton<LoadingManager>.exists && Singleton<LoadingManager>.instance.m_currentlyLoading) { czas = 1f; return; }
                enabled = false;
                try
                {
                    if (!LocaleManager.exists) return;
                    var zapisany = new SavedString(Settings.localeID, Settings.gameSettingsFile, DefaultSettings.localeID).value;
                    var obecny = LocaleManager.instance.language;
                    if (!string.IsNullOrEmpty(zapisany) && !string.Equals(zapisany, obecny, StringComparison.OrdinalIgnoreCase))
                    {
                        int i = LocaleManager.instance.GetLocaleIndex(zapisany);
                        if (i < 0) return;
                        LocaleManager.instance.LoadLocaleByIndex(i);
                        Log.Info("Język gry: inny mod wczytał „" + obecny + "” zamiast wybranego w opcjach „" + zapisany + "” – przywrócono.");
                    }
                }
                catch (Exception e) { Log.Blad("Język gry: " + e.Message); }
                finally { Destroy(gameObject); obiekt = null; }
            }
        }
    }
}
