using System;
using System.Reflection;
using ColossalFramework;
using UnityEngine;

namespace LimityBezGranic
{
    // 17.12 (GitHub #12): Prop Painter: Revisited (Workshop 2685506044) trzyma kolory propów w tablicy new Color[65536],
    // indeks = numer propa. W pełnym trybie numery sięgają 262 143, więc kopia propa z wyższym numerem wychodziła poza
    // tablicę: wyjątek w kopiowaniu (Move It) i w rysowaniu. Wyjątek w PropInstance.RenderInstance przerywał rysowanie
    // reszty propów i drzew w kadrze – stąd „znikające” obiekty wokół.
    // Poszerzamy tablicę przed wczytaniem danych miasta. Odczyt Prop Paintera przyjmuje tylko zapis o długości równej
    // tablicy (w nagłówku zawsze 65 536), więc po poszerzeniu pomija kolory – po wczytaniu miasta czytamy je sami.
    // Zapis zostaje jego: nagłówek 65 536, a za nim tyle wpisów, ile gra ma miejsc na propy.
    // Metod Prop Paintera NIE łatamy: łatanie jego PropPainterDataContainer.Deserialize wywracało grę natywnie (próba 17.12).
    internal static class ZgodnoscPropPainter
    {
        private const string Klucz = "PropPainter";
        private const int WpisowGry = 65536;
        private static readonly Color Brak = new Color(0f, 0f, 0f, 1f / 255f); // „bez własnego koloru”
        private static FieldInfo pole;

        // W OnCreated: wszystkie mody są już wczytane, a danych miasta jeszcze nie ma.
        internal static void Zastosuj()
        {
            if (!Gra.Przerobiona || !Propy.Aktywny) return;
            if (pole == null)
            {
                // Typy Prop Paintera używają Move It – bez niego nie sięgamy po nie w ogóle.
                Assembly pp = null; bool moveIt = false;
                foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string n = z.GetName().Name;
                    if (n == "PropPainter") pp = z; else if (n == "MoveIt") moveIt = true;
                }
                if (pp == null || !moveIt) return;
                var f = pp.GetType("PropPainter.PPManager", false)?.GetField("m_colors", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (f == null || f.FieldType != typeof(Color[]))
                {
                    Log.Info("Prop Painter: inna budowa moda – kolory bez zmian.");
                    return;
                }
                pole = f;
            }
            var stara = pole.GetValue(null) as Color[];
            if (stara == null || stara.Length >= Propy.Maks) return;
            var nowa = new Color[Propy.Maks];
            for (int i = 0; i < nowa.Length; i++) nowa[i] = Brak;
            pole.SetValue(null, nowa);
            Log.Info("Prop Painter: kolory propów " + stara.Length + " → " + nowa.Length + ".");
        }

        // Po wczytaniu zapisanego miasta (nowe miasto Prop Painter czyści sam).
        internal static void PoWczytaniu()
        {
            if (pole == null) return;
            var kolory = (Color[])pole.GetValue(null);
            if (kolory.Length <= WpisowGry) return;
            byte[] dane;
            var magazyn = Singleton<SimulationManager>.instance.m_serializableDataStorage;
            lock (magazyn) if (!magazyn.TryGetValue(Klucz, out dane)) return;
            int ile = Wczytaj(kolory, dane);
            Log.Info(ile < 0 ? "Prop Painter: nieznany format kolorów – bez własnych kolorów." : "Prop Painter: wczytano kolory propów: " + ile + ".");
        }

        // Dane: nagłówek DataSerializer, UInt24 = 65 536, potem na każdy prop 4 bajty a, r, g, b – aż do końca danych.
        // Wynik: liczba propów z własnym kolorem, −1 = nie ten format. Warunek „ma kolor” jak w Prop Painterze.
        internal static int Wczytaj(Color[] kolory, byte[] dane)
        {
            for (int i = 0; i < kolory.Length; i++) kolory[i] = Brak;
            if (dane == null) return -1;
            foreach (int wpisow in new[] { kolory.Length, WpisowGry })
            {
                int od = dane.Length - 4 * wpisow;
                if (od < 3 || ((dane[od - 3] << 16) | (dane[od - 2] << 8) | dane[od - 1]) != WpisowGry) continue;
                int ile = 0;
                for (int i = 0, p = od; i < wpisow; i++, p += 4)
                    if (dane[p] != 1 && dane[p + 1] != 0 && dane[p + 2] != 0 && dane[p + 3] != 0)
                    { kolory[i] = new Color32(dane[p + 1], dane[p + 2], dane[p + 3], 255); ile++; }
                return ile;
            }
            return -1;
        }
    }
}
