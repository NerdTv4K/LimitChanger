using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LimityBezGranic.Patch
{
    // Sprawdza przed startem gry, czy mod jest włączony: w ustawieniach gry (userGameState.cgs) i w Skyve (ModConfig.xml).
    public static class StanModa
    {
        // Powód wyłączenia albo null (włączony lub nie wiadomo).
        public static string Powod(string daneGry, string folderSkyve, string idModa)
        {
            try
            {
                var plik = Path.Combine(Path.Combine(daneGry, "Skyve"), "ModConfig.xml");
                if (Directory.Exists(folderSkyve) && File.Exists(plik) && WykluczonyWSkyve(File.ReadAllText(plik), idModa)) return "wykluczony w Skyve";
            }
            catch { }
            try
            {
                var plik = Path.Combine(daneGry, "userGameState.cgs");
                if (File.Exists(plik) && WylaczonyWGrze(plik, idModa)) return "wyłączony w Menedżerze zawartości";
            }
            catch { }
            return null;
        }

        public static bool WykluczonyWSkyve(string xml, string idModa)
        {
            foreach (Match m in Regex.Matches(xml, @"<SavedModInfo\b.*?</SavedModInfo>", RegexOptions.Singleline))
                if (Regex.IsMatch(m.Value, @"[\\/]" + idModa + @"[\\/]?\s*</Path>") && Regex.IsMatch(m.Value, @"<Excluded>\s*true\s*</Excluded>", RegexOptions.IgnoreCase))
                    return true;
            return false;
        }

        // Klucze gry: „<folder moda><skrót ścieżki>.enabled”. Skrót zależy od ścieżki, więc mogą zostać stare wpisy:
        // wyłączony = jest wpis i ŻADEN nie mówi „włączony”. Kopia lokalna (LimityBezGranic…) też liczy się jako włączona.
        public static bool WylaczonyWGrze(string plik, string idModa)
        {
            bool jest = false;
            using (var fs = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var r = new BinaryReader(fs, Encoding.UTF8))
            {
                if (r.ReadByte() != 'C' || r.ReadByte() != 'G' || r.ReadByte() != 'S' || r.ReadByte() != 'F') return false;
                if (r.ReadUInt16() < 2) return false;
                for (int n = r.ReadInt32(); n > 0; n--) { r.ReadString(); r.ReadInt32(); }
                var wzor = new Regex("^(" + idModa + @"|LimityBezGranic)-?\d+\.enabled$");
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    var klucz = r.ReadString();
                    bool v = r.ReadBoolean();
                    if (!wzor.IsMatch(klucz)) continue;
                    if (v) return false;
                    jest = true;
                }
            }
            return jest;
        }
    }
}