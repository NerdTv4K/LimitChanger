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
                if (File.Exists(plik) && WylaczonyWGrze(plik, idModa, true, n => FolderExists(daneGry, n))) return "wyłączony w Menedżerze zawartości";
            }
            catch { }
            try { if (Odsubskrybowany(folderSkyve, idModa)) return "odsubskrybowany na Steamie"; }
            catch { }
            return null;
        }

        // Dowolny mod po nazwie folderu (np. HundredTiles w Addons\Mods): wyłączony w grze albo wykluczony w Skyve → powód.
        public static string PowodFolderu(string daneGry, string folder)
        {
            try
            {
                var plik = Path.Combine(Path.Combine(daneGry, "Skyve"), "ModConfig.xml");
                if (File.Exists(plik) && WykluczonyWSkyve(File.ReadAllText(plik), Regex.Escape(folder))) return "wykluczony w Skyve";
            }
            catch { }
            try
            {
                var plik = Path.Combine(daneGry, "userGameState.cgs");
                if (File.Exists(plik) && WylaczonyWGrze(plik, Regex.Escape(folder), false)) return "wyłączony w Menedżerze zawartości";
            }
            catch { }
            return null;
        }

        // Odsubskrybowany: Steam usuwa mod ze swojego spisu (workshop\appworkshop_255710.acf), ale folder z plikiem .ipatch
        // potrafi zostać na dysku, a Patch Loader uruchamia wszystko, co znajdzie – gra była przerobiona bez moda.
        // Brak spisu albo nieczytelny = nie wiadomo (false). Kopia lokalna moda (Addons\Mods, Files\Mods) = mod jest.
        private static bool Odsubskrybowany(string folderSkyve, string idModa)
        {
            var gra = Directory.GetCurrentDirectory();
            var spis = Path.Combine(Path.GetDirectoryName(folderSkyve), "..\\..\\appworkshop_255710.acf");
            if (!File.Exists(spis) || !BrakWSpisieSteama(File.ReadAllText(spis), idModa)) return false;
            var dane = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Colossal Order\\Cities_Skylines\\Addons\\Mods");
            return !KopiaLokalna(dane) && !KopiaLokalna(Path.Combine(gra, "Files\\Mods"));
        }

        // A local copy in Addons\Mods or Files\Mods. When a folder cannot be checked: true (as before).
        private static bool FolderExists(string daneGry, string name)
        {
            try
            {
                return Directory.Exists(Path.Combine(Path.Combine(daneGry, "Addons\\Mods"), name)) || Directory.Exists(Path.Combine(Path.Combine(Directory.GetCurrentDirectory(), "Files\\Mods"), name));
            }
            catch { return true; }
        }

        private static bool KopiaLokalna(string mody)
        {
            return Directory.Exists(mody) && Directory.GetFiles(mody, "LimityBezGranic.dll", SearchOption.AllDirectories).Length > 0;
        }

        // Spis musi być kompletny (obie sekcje i jakieś mody), żeby brak wpisu coś znaczył.
        public static bool BrakWSpisieSteama(string acf, string idModa)
        {
            if (acf.IndexOf("\"WorkshopItemsInstalled\"", StringComparison.Ordinal) < 0 || acf.IndexOf("\"WorkshopItemDetails\"", StringComparison.Ordinal) < 0) return false;
            if (!acf.TrimEnd().EndsWith("}") || !Regex.IsMatch(acf, "\"\\d{6,}\"\\s*\\{")) return false;
            return !Regex.IsMatch(acf, "\"" + idModa + "\"\\s*\\{");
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
        public static bool WylaczonyWGrze(string plik, string idModa) { return WylaczonyWGrze(plik, idModa, true); }
        public static bool WylaczonyWGrze(string plik, string idModa, bool nasz) { return WylaczonyWGrze(plik, idModa, nasz, null); }

        // folderExists: an "enabled" entry left by a deleted local copy (LimityBezGranic1279272626 = True) must not count.
        // The game never removes such entries, so a mod switched off by the player looked switched on, the patch changed the
        // game and the mod itself was not there to match it. Entries of existing folders work as before.
        public static bool WylaczonyWGrze(string plik, string idModa, bool nasz, Func<string, bool> folderExists)
        {
            bool jest = false;
            using (var fs = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var r = new BinaryReader(fs, Encoding.UTF8))
            {
                if (r.ReadByte() != 'C' || r.ReadByte() != 'G' || r.ReadByte() != 'S' || r.ReadByte() != 'F') return false;
                if (r.ReadUInt16() < 2) return false;
                for (int n = r.ReadInt32(); n > 0; n--) { r.ReadString(); r.ReadInt32(); }
                var wzor = new Regex("^(" + idModa + (nasz ? "|LimityBezGranic" : "") + @")-?\d+\.enabled$");
                // The Workshop entry always counts: only names of local copies are checked against the disk.
                var workshop = new Regex("^" + idModa + @"-?\d+\.enabled$");
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    var klucz = r.ReadString();
                    bool v = r.ReadBoolean();
                    if (!wzor.IsMatch(klucz)) continue;
                    if (v && folderExists != null && !workshop.IsMatch(klucz) && !folderExists(klucz.Substring(0, "LimityBezGranic".Length))) continue;
                    if (v) return false;
                    jest = true;
                }
            }
            return jest;
        }
    }
}