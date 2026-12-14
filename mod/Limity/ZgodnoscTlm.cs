using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Xml;
using HarmonyLib;

namespace LimityBezGranic
{
    // 14.12 (GitHub #7, 1.0.31): Transport Lines Manager trzyma dozwolone zajezdnie linii w SimpleXmlHashSet<ushort>
    // (numery budynków). Pełny tryb poszerza numery budynków do uint, więc w przerobionym TLM to SimpleXmlHashSet<uint>,
    // a jego ReadXml czyta elementy przez XmlSerializer(typeof(TValue)) – oczekuje <unsignedInt>, a zapisy zrobione bez
    // pełnego trybu mają <unsignedShort>. Odczyt się wywracał („There is an error in XML document”), TLM odrzucał CAŁĄ
    // konfigurację linii (budżety, pojazdy, ceny, zajezdnie) i potem w każdym kroku symulacji leciał NullReferenceException
    // (EditVehicleUsedCount, GetBudgetMultiplierLineWithIndexes). Tu ReadXml przyjmuje liczbę z dowolnej nazwy elementu
    // – w obu trybach, więc zapis z pełnego trybu (<unsignedInt>) wczyta się też w podstawowym, jeśli numer mieści się w ushort.
    internal static class ZgodnoscTlm
    {
        private const string NazwaTypu = "Commons.Utils.UtilitiesClasses.SimpleXmlHashSet`1";
        private static readonly HashSet<string> zrobione = new HashSet<string>();

        internal static void Zastosuj()
        {
            int ile = 0;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type ogolny;
                try { ogolny = z.GetType(NazwaTypu, false); } catch { continue; }
                if (ogolny == null || !ogolny.IsGenericTypeDefinition) continue;
                ile += Zaloz(ogolny, typeof(uint), nameof(CzytajUint));
                ile += Zaloz(ogolny, typeof(ushort), nameof(CzytajUshort));
            }
            if (ile > 0) Log.Info("Transport Lines Manager: odczyt list zajezdni z zapisów obu trybów włączony (" + ile + ").");
        }

        private static int Zaloz(Type ogolny, Type arg, string prefiks)
        {
            var typ = ogolny.MakeGenericType(arg);
            string klucz = ogolny.Assembly.FullName + "|" + arg.Name;
            if (zrobione.Contains(klucz)) return 0;
            var metoda = typ.GetMethod("ReadXml", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(XmlReader) }, null);
            if (metoda == null) return 0;
            zrobione.Add(klucz);
            Latki.Harmony.Patch(metoda, prefix: new HarmonyMethod(typeof(ZgodnoscTlm), prefiks));
            Samotest(typ, metoda, arg);
            return 1;
        }

        // Od razu sprawdza w grze, że łatka działa: lista w formacie drugiego trybu musi się wczytać.
        private static void Samotest(Type typ, MethodInfo metoda, Type arg)
        {
            try
            {
                string obcy = arg == typeof(uint) ? "unsignedShort" : "unsignedInt";
                var zbior = Activator.CreateInstance(typ);
                using (var r = XmlReader.Create(new System.IO.StringReader("<D><" + obcy + ">5803</" + obcy + "><" + obcy + ">7</" + obcy + "></D>")))
                {
                    r.MoveToContent();
                    metoda.Invoke(zbior, new object[] { r });
                }
                Log.Info("Transport Lines Manager: test odczytu <" + obcy + "> w liście " + arg.Name + ": " + ((int)typ.GetProperty("Count").GetValue(zbior, null) == 2 ? "OK" : "BŁĄD"));
            }
            catch (Exception e) { Log.Blad("Transport Lines Manager: test odczytu " + arg.Name + ": " + (e.InnerException ?? e).Message); }
        }

        private static bool CzytajUint(object __instance, XmlReader reader)
        {
            var zbior = __instance as HashSet<uint>;
            if (zbior == null) return true;
            foreach (var v in Czytaj(reader)) zbior.Add((uint)v);
            return false;
        }

        private static bool CzytajUshort(object __instance, XmlReader reader)
        {
            var zbior = __instance as HashSet<ushort>;
            if (zbior == null) return true;
            foreach (var v in Czytaj(reader)) if (v <= ushort.MaxValue) zbior.Add((ushort)v);
            return false;
        }

        // Jak oryginalny ReadXml, ale bez XmlSerializer: każdy element-dziecko to jedna liczba, nazwa elementu bez znaczenia.
        private static List<ulong> Czytaj(XmlReader reader)
        {
            var wynik = new List<ulong>();
            if (reader.IsEmptyElement)
            {
                reader.Read();
                return wynik;
            }
            reader.ReadStartElement();
            while (reader.NodeType != XmlNodeType.EndElement && reader.NodeType != XmlNodeType.None)
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    reader.Read();
                    continue;
                }
                string tekst = reader.ReadElementContentAsString();
                if (ulong.TryParse(tekst.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong v) && v <= uint.MaxValue)
                    wynik.Add(v);
            }
            if (reader.NodeType == XmlNodeType.EndElement) reader.ReadEndElement();
            return wynik;
        }
    }
}
