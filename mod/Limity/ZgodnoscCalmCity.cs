using System;
using System.Reflection;
using ColossalFramework;

namespace LimityBezGranic
{
    // 13.12 (Discord, Shanghai kid; Calm City Simulation, Workshop 3699471053): „Array index is out of range” przy
    // wznawianiu gry, w CalmCity.CooldownManager.ShouldRunCitizen – także w trybie podstawowym.
    // Calm City trzyma czasy odnowienia mieszkańców w tablicach new uint[1048576] (limit gry), indeks = numer mieszkańca.
    // LC podnosi limit mieszkańców (np. do 4 194 304), więc mieszkańcy o wyższych numerach wychodzili poza tablicę.
    // Tu poszerzamy obie tablice do rozmiaru tablicy mieszkańców gry (z zachowaniem zawartości) – Calm City tworzy je
    // tylko raz, w OnEnabled. Samego Calm City nie zmieniamy.
    internal static class ZgodnoscCalmCity
    {
        internal static void Dopasuj()
        {
            Type typ = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "CalmCity") { typ = z.GetType("CalmCity.CooldownManager", false); break; }
            if (typ == null) return;
            int potrzeba = Singleton<CitizenManager>.instance.m_citizens.m_buffer.Length;
            const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var nazwa in new[] { "citizenCooldowns", "touristCooldowns" })
            {
                var pole = typ.GetField(nazwa, S);
                var stara = pole?.GetValue(null) as uint[];
                if (stara == null || stara.Length >= potrzeba) continue;
                var nowa = new uint[potrzeba];
                Array.Copy(stara, nowa, stara.Length);
                pole.SetValue(null, nowa);
                Log.Info("Calm City Simulation: " + nazwa + " " + stara.Length + " → " + potrzeba + ".");
            }
        }
    }
}
