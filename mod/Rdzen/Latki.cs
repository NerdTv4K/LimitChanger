using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework;
using ColossalFramework.Plugins;
using HarmonyLib;
using UnityEngine;

namespace LimityBezGranic
{
    internal static class Log
    {
        // W teście offline (poza grą) UnityEngine.Debug nie działa – komunikaty idą do zbieracza.
        internal static Action<string, bool> Zbieracz;

        internal static void Info(string tekst)
        {
            if (Zbieracz != null) Zbieracz(tekst, false);
            else Debug.Log("[Limity Bez Granic] " + tekst);
        }

        internal static void Blad(string tekst)
        {
            if (Zbieracz != null) Zbieracz(tekst, true);
            else Debug.LogError("[Limity Bez Granic] " + tekst);
        }
    }

    // W jakim miejscu IL podmieniać stałą.
    internal enum Gdzie
    {
        Wszedzie,    // każde wystąpienie w metodzie
        Porownanie,  // tylko gdy zaraz po niej jest porównanie/skok warunkowy (ogranicznik pętli)
        Mnozenie,    // tylko gdy zaraz po niej jest mnożenie (podział pracy na klatki symulacji)
        PorownaniePola, // tylko „pole >= stała” (np. kontrola numeru węzła), a nie licznik pętli
    }

    // Wspólne narzędzia do łatek Harmony.
    internal static class Latki
    {
        internal const string HarmonyId = "pl.citygiant.limitybezgranic";
        internal const string KluczModu = "User/Limity Bez Granic";
        private static Harmony harmony;

        internal struct Regula
        {
            internal int Skad, Dokad;
            internal Gdzie Gdzie;
            internal bool Opcjonalna; // brak trafienia nie jest błędem
        }

        // Test offline (bez gry): tylko rejestracja reguł, bez zakładania łatek i bez dostępu do menedżerów.
        internal static bool TrybTestu;
        internal static Dictionary<MethodBase, List<Regula>> Reguly => reguly;

        // Prefiks/postfiks na metodzie gry (nazwy metod klasy z łatkami; null = brak).
        internal static void Zaloz(Type typ, string metoda, Type klasa, string prefiks, string postfiks)
        {
            var m = AccessTools.Method(typ, metoda);
            if (m == null)
            {
                Log.Blad("Brak metody " + typ.Name + "." + metoda);
                return;
            }
            if (TrybTestu) return;
            Harmony.Patch(m, prefix: prefiks == null ? null : new HarmonyMethod(klasa, prefiks),
                postfix: postfiks == null ? null : new HarmonyMethod(klasa, postfiks));
        }

        // Czy włączony jest mod zawierający zestaw (DLL) o podanej nazwie, np. "TrafficManager".
        internal static readonly HashSet<string> ZestawyTestowe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static bool WlaczonyZestaw(string nazwa)
        {
            if (TrybTestu) return ZestawyTestowe.Contains(nazwa);
            foreach (PluginManager.PluginInfo plugin in Singleton<PluginManager>.instance.GetPluginsInfo())
            {
                if (!plugin.isEnabled) continue;
                foreach (var zestaw in plugin.GetAssemblies())
                    if (string.Equals(zestaw.GetName().Name, nazwa, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // Dokładnie ten znacznik zapisu (bez ogólnego klucza moda).
        internal static bool Znacznik(string klucz)
        {
            var slownik = Singleton<SimulationManager>.instance?.m_metaData?.m_modOverride;
            return slownik != null && slownik.TryGetValue(klucz, out bool jest) && jest;
        }

        // Reguły zbierane od wszystkich limitów; transpilery zakładamy raz, na końcu.
        private static readonly Dictionary<MethodBase, List<Regula>> reguly = new Dictionary<MethodBase, List<Regula>>();
        private static readonly HashSet<MethodBase> zalatane = new HashSet<MethodBase>();

        internal static Harmony Harmony => harmony ?? (harmony = new Harmony(HarmonyId));

        internal static void Zastosuj()
        {
            Pojazdy.Zastosuj();
            DuzeLimity.Zastosuj();
            PostacieWRuchu.Zastosuj();
            Drzewa.Zastosuj();
            Siatka.Zastosuj();
            Propy.Zastosuj();
            ZapisDoChmury.Zastosuj();
            Linie.Zastosuj();
            ZalozTranspilery();
            Harmony.Patch(AccessTools.Method(typeof(LoadingManager), "LoadLevelComplete"),
                prefix: new HarmonyMethod(typeof(Latki), nameof(PoWczytaniu)));
            // Zawsze: przed wczytaniem sprawdzamy, czy zapis nie wymaga limitu wyłączonego przez gracza (Wybor);
            // bez łatki dodatkowo, czy nie jest to zapis z pełnego trybu.
            Harmony.Patch(AccessTools.Method(typeof(LoadingManager), "LoadLevel",
                        new[] { typeof(ColossalFramework.Packaging.Package.Asset), typeof(string), typeof(string), typeof(SimulationMetaData), typeof(bool) }),
                    prefix: new HarmonyMethod(typeof(Gra), nameof(Gra.PrzedWczytaniemPoziomu)) { priority = Priority.First });
        }

        // Wywoływane przy tworzeniu poziomu (menedżery już istnieją), zanim gra wczyta miasto.
        internal static void PowiekszTablice()
        {
            if (Pojazdy.Aktywny && Singleton<VehicleManager>.exists) Pojazdy.Powieksz();
            DuzeLimity.PowiekszWszystko();
            if (Drzewa.Aktywny && Singleton<TreeManager>.exists) Drzewa.Powieksz();
            Siatka.PowiekszWszystko();
            Linie.Powieksz();
        }

        internal static void Cofnij()
        {
            harmony?.UnpatchAll(HarmonyId);
            reguly.Clear();
            zalatane.Clear();
            ZnacznikiDoZapisu.Clear();
        }

        // Czy włączony jest inny mod (po nazwie z menedżera treści)? Wtedy dany limit zostawiamy jemu.
        internal static bool WlaczonyMod(string nazwa) => WlaczonyMod(nazwa, false);

        // poczatek = true: wystarczy, że nazwa moda zaczyna się od podanego tekstu (np. "TM:PE 11.9").
        internal static bool WlaczonyMod(string nazwa, bool poczatek)
        {
            if (TrybTestu) return false;
            foreach (PluginManager.PluginInfo plugin in Singleton<PluginManager>.instance.GetPluginsInfo())
            {
                if (!plugin.isEnabled) continue;
                foreach (var instancja in plugin.GetInstances<ICities.IUserMod>())
                {
                    string n = instancja.Name ?? "";
                    if (poczatek ? n.StartsWith(nazwa, StringComparison.OrdinalIgnoreCase) : string.Equals(n, nazwa, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        // Czy zapis był zrobiony z powiększonym limitem (przez nas albo przez wskazany stary mod)?
        internal static bool ZapisRozszerzony(params string[] klucze)
        {
            var slownik = Singleton<SimulationManager>.instance?.m_metaData?.m_modOverride;
            if (slownik == null) return false;
            if (slownik.TryGetValue(KluczModu, out bool nasz) && nasz) return true;
            foreach (string klucz in klucze)
                if (slownik.TryGetValue(klucz, out bool jest) && jest) return true;
            return false;
        }

        // Znaczniki zgodne ze starymi modami: miasto zapisane z naszym modem otworzą też tamte.
        internal static readonly List<string> ZnacznikiDoZapisu = new List<string>();
        internal const string ZnacznikDrzew = "User/Limity Bez Granic/Drzewa 2097152";

        private static void PoWczytaniu()
        {
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                dane.m_modOverride[KluczModu] = true;
                foreach (string klucz in ZnacznikiDoZapisu) dane.m_modOverride[klucz] = true;
                // Drzewa ponad 262 144 idą w osobnym bloku danych – znacznik pozwala przed wczytaniem sprawdzić,
                // czy zapis potrzebuje limitu drzew (Wybor).
                if (Drzewa.Aktywny) dane.m_modOverride[ZnacznikDrzew] = true;
                else if (Drzewa.ObcyMod == null) dane.m_modOverride.Remove(ZnacznikDrzew);
            }
        }

        // Rejestracja podmiany stałych liczbowych (ldc.i4) w metodzie; pary: skąd, dokąd, skąd, dokąd...
        internal static void Zamien(MethodBase metoda, Gdzie gdzie, params int[] parySkadDokad) => Zamien(metoda, gdzie, false, parySkadDokad);

        internal static void Zamien(MethodBase metoda, Gdzie gdzie, bool opcjonalnie, params int[] parySkadDokad)
        {
            if (metoda == null)
            {
                Log.Blad("Nie znaleziono metody do łatki.");
                return;
            }
            if (!reguly.TryGetValue(metoda, out var lista)) reguly[metoda] = lista = new List<Regula>();
            for (int i = 0; i + 1 < parySkadDokad.Length; i += 2)
            {
                var nowa = new Regula { Skad = parySkadDokad[i], Dokad = parySkadDokad[i + 1], Gdzie = gdzie, Opcjonalna = opcjonalnie };
                int jest = lista.FindIndex(r => r.Skad == nowa.Skad && r.Gdzie == nowa.Gdzie);
                if (jest < 0) lista.Add(nowa);
                else if (!opcjonalnie) lista[jest] = nowa; // reguła obowiązkowa ma pierwszeństwo
            }
        }

        // Ta sama podmiana we wszystkich przeciążeniach metod o podanej nazwie ("Typ.Metoda", typy zagnieżdżone przez '+').
        // Przy kilku przeciążeniach reguły są opcjonalne w każdym z osobna (nie każde musi zawierać stałą).
        internal static void Zamien(string typIMetoda, Gdzie gdzie, params int[] parySkadDokad) => Zamien(typIMetoda, gdzie, false, parySkadDokad);

        internal static void Zamien(string typIMetoda, Gdzie gdzie, bool opcjonalnie, params int[] parySkadDokad)
        {
            var metody = Metody(typIMetoda);
            if (metody.Count == 0) Log.Blad("Nie znaleziono metody " + typIMetoda);
            foreach (var m in metody) Zamien(m, gdzie, opcjonalnie || metody.Count > 1, parySkadDokad);
        }

        internal static void ZamienStale(MethodBase metoda, params int[] parySkadDokad) => Zamien(metoda, Gdzie.Wszedzie, parySkadDokad);

        internal static void ZamienOgraniczniki(MethodBase metoda, int skad, int dokad) => Zamien(metoda, Gdzie.Porownanie, skad, dokad);

        internal static List<MethodBase> Metody(string typIMetoda)
        {
            var wynik = new List<MethodBase>();
            int kropka = typIMetoda.LastIndexOf('.');
            var typ = AccessTools.TypeByName(typIMetoda.Substring(0, kropka));
            if (typ == null) return wynik;
            string nazwa = typIMetoda.Substring(kropka + 1);
            const BindingFlags flagi = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            if (nazwa == ".ctor") wynik.AddRange(typ.GetConstructors(flagi));
            else
                foreach (var m in typ.GetMethods(flagi))
                    if (m.Name == nazwa && !m.IsAbstract && !m.IsGenericMethodDefinition) wynik.Add(m);
            return wynik;
        }

        internal static MethodBase Metoda(Type typ, string nazwa, params Type[] parametry) =>
            parametry.Length == 0 ? AccessTools.Method(typ, nazwa) : AccessTools.Method(typ, nazwa, parametry);

        // Zakłada transpilery na wszystkie metody, dla których zarejestrowano reguły (każdą metodę raz).
        internal static void ZalozTranspilery()
        {
            if (TrybTestu) return;
            var transpiler = new HarmonyMethod(typeof(Latki), nameof(TranspilerStalych));
            int ile = 0, bledy = 0;
            foreach (var metoda in new List<MethodBase>(reguly.Keys))
            {
                if (zalatane.Contains(metoda)) Harmony.Unpatch(metoda, HarmonyPatchType.Transpiler, HarmonyId);
                try
                {
                    Harmony.Patch(metoda, transpiler: transpiler);
                    zalatane.Add(metoda);
                    ile++;
                }
                catch (Exception e)
                {
                    bledy++;
                    Log.Blad("Nie udało się załatać " + Opis(metoda) + ": " + e.Message);
                }
            }
            Log.Info("Podmiana stałych: " + ile + " metod" + (bledy > 0 ? ", błędów: " + bledy : "") + ".");
        }

        internal static string Opis(MethodBase m) => m.DeclaringType?.FullName + "." + m.Name;

        internal static bool JestPorownaniem(OpCode k) =>
            k == OpCodes.Blt || k == OpCodes.Blt_S || k == OpCodes.Bge || k == OpCodes.Bge_S ||
            k == OpCodes.Bgt || k == OpCodes.Bgt_S || k == OpCodes.Ble || k == OpCodes.Ble_S ||
            k == OpCodes.Blt_Un || k == OpCodes.Blt_Un_S || k == OpCodes.Bge_Un || k == OpCodes.Bge_Un_S ||
            k == OpCodes.Bgt_Un || k == OpCodes.Bgt_Un_S || k == OpCodes.Ble_Un || k == OpCodes.Ble_Un_S ||
            k == OpCodes.Beq || k == OpCodes.Beq_S || k == OpCodes.Bne_Un || k == OpCodes.Bne_Un_S ||
            k == OpCodes.Clt || k == OpCodes.Clt_Un || k == OpCodes.Cgt || k == OpCodes.Cgt_Un || k == OpCodes.Ceq;

        private static bool Pasuje(Gdzie gdzie, OpCode poprzedni, OpCode nastepny)
        {
            switch (gdzie)
            {
                case Gdzie.Porownanie: return JestPorownaniem(nastepny);
                case Gdzie.PorownaniePola: return JestPorownaniem(nastepny) && poprzedni == OpCodes.Ldfld;
                case Gdzie.Mnozenie: return nastepny == OpCodes.Mul || nastepny == OpCodes.Mul_Ovf || nastepny == OpCodes.Mul_Ovf_Un;
                default: return true;
            }
        }

        internal static IEnumerable<CodeInstruction> TranspilerStalych(MethodBase __originalMethod, IEnumerable<CodeInstruction> instructions)
        {
            var lista = new List<CodeInstruction>(instructions);
            if (!reguly.TryGetValue(__originalMethod, out var r)) return lista;
            var trafienia = new int[r.Count];
            for (int i = 0; i < lista.Count; i++)
            {
                // Pełne ldc.i4 albo krótkie ldc.i4.s (stałe -128..127, np. 48 bloków stref na klatkę).
                int wartosc;
                if (lista[i].opcode == OpCodes.Ldc_I4 && lista[i].operand is int w4) wartosc = w4;
                else if (lista[i].opcode == OpCodes.Ldc_I4_S && lista[i].operand is sbyte w1) wartosc = w1;
                else if (lista[i].opcode == OpCodes.Ldc_I4_S && lista[i].operand is byte w1b) wartosc = (sbyte)w1b;
                else continue;
                OpCode nastepny = i + 1 < lista.Count ? lista[i + 1].opcode : OpCodes.Nop;
                OpCode poprzedni = i > 0 ? lista[i - 1].opcode : OpCodes.Nop;
                for (int k = 0; k < r.Count; k++)
                    if (r[k].Skad == wartosc && Pasuje(r[k].Gdzie, poprzedni, nastepny))
                    {
                        lista[i].opcode = OpCodes.Ldc_I4;
                        lista[i].operand = r[k].Dokad;
                        trafienia[k]++;
                        break;
                    }
            }
            int razem = 0;
            for (int k = 0; k < r.Count; k++)
            {
                razem += trafienia[k];
                if (trafienia[k] == 0 && !r[k].Opcjonalna)
                    Log.Blad("Brak stałej " + r[k].Skad + " (" + r[k].Gdzie + ") w " + Opis(__originalMethod));
            }
            return lista;
        }
    }
}
