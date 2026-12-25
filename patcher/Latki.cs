using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Patch.API;

namespace LimityBezGranic.Patch
{
    // Wspólny stan łatek (PatchLoader wykonuje je przed startem gry).
    internal static class Stan
    {
        internal static HashSet<string> Klucze, Podwojne;
        internal static string FolderGry;
        internal static AssemblyDefinition ICities;
        internal static AnalizaId Analiza;
        internal static string PlikLogu;

        // Zgoda gracza (okno w menu głównym / opcje moda) zapisana w pliku: „tak” = przerabiamy grę i podmieniamy DLL modów.
        internal const string NazwaPlikuZgody = "LimityBezGranic_zgoda.txt";
        internal static bool Zgoda(IPaths p)
        {
            try
            {
                if (!ModWlaczony) return false;
                var f = Path.Combine(p.AppDataPath, NazwaPlikuZgody);
                if (!(File.Exists(f) && File.ReadAllText(f).Trim().Equals("tak", StringComparison.OrdinalIgnoreCase))) return false;
                if (HundredTiles(p)) { Log("HundredTiles włączony – pełny tryb niedostępny (HundredTiles wymaga niezmienionego kodu gry), gra i mody bez zmian."); return false; }
                return true;
            }
            catch { return false; }
        }

        // 12.12 (vila): HundredTiles przy starcie porównuje 405 metod gry z kodem czystej gry (sygnatura + IL). Pełny tryb
        // zmienia numery ushort → uint w sygnaturach (np. AirportAuxBuildingAI.FindRoadAccess), więc HundredTiles przerywał
        // wczytanie miasta („Reviewed method signature missing”). Jego kod jest w plikach .bin z sumami SHA256 – nie da się
        // go dopasować. Przy włączonym HundredTiles zostaje tryb lekki: gra bez zmian, DLL modów przywrócone do oryginałów.
        private static bool? ht;
        internal static bool HundredTiles(IPaths p)
        {
            if (ht != null) return ht.Value;
            ht = false;
            try
            {
                var dane = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colossal Order\\Cities_Skylines");
                foreach (var baza in new[] { p.WorkshopModsPath, p.AppDataModsPath, p.FilesModsPath })
                {
                    if (string.IsNullOrEmpty(baza) || !Directory.Exists(baza)) continue;
                    foreach (var folder in Directory.GetDirectories(baza))
                    {
                        if (!File.Exists(Path.Combine(folder, "HundredTiles.Loader.dll"))) continue;
                        if (StanModa.PowodFolderu(dane, Path.GetFileName(folder)) == null) { ht = true; return true; }
                    }
                }
            }
            catch { }
            return false;
        }

        // Czy sam mod jest włączony. Patch Loader uruchamia .ipatch także z modów wyłączonych i wykluczonych w Skyve
        // (znacznik .excluded honoruje tylko przy łatce „LoadOrder”, a Skyve nazywa swoją „Skyve-CS1”). Gra była wtedy
        // przerobiona (tablica postaci 262 144), a moda, który dopasowuje wczytywanie, nie było – każda mapa kończyła się
        // „EndDeserialize(CitizenManager) tag mismatch”. Gdy stanu nie da się ustalić: true (jak dawniej).
        private const string IdModa = "3848143085", IdSkyve = "2881031511";
        private static bool? wlaczony;
        internal static string PowodWylaczenia = "";
        internal static bool ModWlaczony
        {
            get
            {
                if (wlaczony == null)
                {
                    var dane = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colossal Order\\Cities_Skylines");
                    PowodWylaczenia = StanModa.Powod(dane, Path.Combine(Directory.GetCurrentDirectory(), "..\\..\\workshop\\content\\255710\\" + IdSkyve), IdModa) ?? "";
                    wlaczony = PowodWylaczenia.Length == 0;
                }
                return wlaczony.Value;
            }
        }

        internal static void Log(string tekst)
        {
            try { if (PlikLogu != null) File.AppendAllText(PlikLogu, DateTime.Now.ToString("HH:mm:ss.fff") + " " + tekst + Environment.NewLine); }
            catch { }
        }
    }

    // 1) Assembly-CSharp + ICities: numery wszystkich obiektów ushort → uint; zapis numerów 24-bitowy; limit postaci w ruchu.
    //    Tylko za zgodą gracza – bez niej gra zostaje bez zmian (mod działa wtedy w trybie 65 536).
    public sealed class PatchGry : IPatch
    {
        public int PatchOrderAsc => 1000; // po FPS Booster i Skyve – analiza obejmuje też ich zmiany
        public AssemblyToPatch PatchTarget => new AssemblyToPatch("Assembly-CSharp", new Version(0, 0, 0, 0));

        public AssemblyDefinition Execute(AssemblyDefinition assemblyDefinition, ILogger logger, string patcherWorkingPath, IPaths gamePaths)
        {
            Stan.PlikLogu = Path.Combine(gamePaths.LogsPath, "LimityBezGranic.Patch.log"); // log czyści PatchModow (pierwsza łatka)
            if (!Stan.Zgoda(gamePaths))
            {
                Stan.Log(Stan.ModWlaczony ? "Brak zgody gracza (" + Stan.NazwaPlikuZgody + ") – gra i mody bez zmian." : "Mod wyłączony – gra bez zmian.");
                logger.Info("Limity Bez Granic: brak zgody – bez zmian");
                return assemblyDefinition;
            }
            var start = DateTime.Now;
            try
            {
                var mod = assemblyDefinition.MainModule;
                var resolver = new DefaultAssemblyResolver();
                resolver.AddSearchDirectory(gamePaths.ManagedFolderPath);
                var icities = AssemblyDefinition.ReadAssembly(Path.Combine(gamePaths.ManagedFolderPath, "ICities.dll"),
                    new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate });
                // Pamięć analizy: tylko dla DOKŁADNIE tego samego kodu (odcisk po łatkach innych modów + wersja łatki).
                // Przy najmniejszej różnicy albo błędzie odczytu – pełna analiza jak dawniej.
                AnalizaId a = null;
                string plikPamieci = null, odcisk = null;
                try
                {
                    var folderPamieci = Path.Combine(gamePaths.AppDataPath, "LimityBezGranic_pamiec_gry");
                    Directory.CreateDirectory(folderPamieci);
                    plikPamieci = Path.Combine(folderPamieci, "analiza.bin");
                    odcisk = PamiecAnalizy.Odcisk(typeof(Stan).Assembly.ManifestModule.ModuleVersionId.ToString(), mod, icities.MainModule);
                    a = PamiecAnalizy.Wczytaj(plikPamieci, odcisk, Obiekty.NowaAnaliza, mod, icities.MainModule);
                    Stan.Log(a != null ? "Gra: analiza z pamięci w " + (int)(DateTime.Now - start).TotalMilliseconds + " ms" : "Gra: brak pasującej pamięci analizy – pełna analiza");
                }
                catch (Exception e) { a = null; Stan.Log("Gra: pamięć analizy nieużyta (" + e.Message + ") – pełna analiza"); }
                if (a == null)
                {
                    a = Obiekty.AnalizujGre(mod, icities.MainModule);
                    try { if (plikPamieci != null && odcisk != null) PamiecAnalizy.Zapisz(plikPamieci, odcisk, a, mod, icities.MainModule); }
                    catch (Exception e) { Stan.Log("Gra: nie zapisano pamięci analizy: " + e.Message); try { File.Delete(plikPamieci); } catch { } }
                }
                var klucze = new HashSet<string>(a.SlotyId());
                klucze.Remove(AnalizaId.Korzen);
                PrzerobkaModu.NowaAnaliza = Obiekty.NowaAnaliza;
                PrzerobkaModu.NazwyLatek = Obiekty.NazwyParametrow(a, mod, icities.MainModule);
                PrzerobkaModu.NazwyZwrotowLatek = Obiekty.NazwyZwrotow(a, mod, icities.MainModule);
                PrzerobkaModu.TypyLatek = new HashSet<string>(Obiekty.Typy);
                var przer = new PrzerabiaczId(mod, a);
                przer.Wykonaj();
                Postacie.Stale(przer);
                var bledy = new List<string>(przer.Bledy);
                SerializerId.Przerob(mod, a, WbudowaneId.Utworz(mod), przer.Raport, bledy);
                Pakowanie.Przerob(mod, przer.Raport, bledy);
                Kompilacja.Przerob(mod, przer.Raport, bledy);
                foreach (var r in przer.Raport) Stan.Log("Gra: " + r);
                foreach (var b in bledy) Stan.Log("Gra ! " + b);
                Stan.ICities = icities;
                Stan.Analiza = a;
                Stan.Klucze = klucze;
                Stan.Podwojne = new HashSet<string>(a.PodwojneUzyte);
                Stan.FolderGry = gamePaths.ManagedFolderPath;
                PrzerobkaModu.KluczeSkryptow = klucze; PrzerobkaModu.PodwojneSkryptow = Stan.Podwojne; PrzerobkaModu.FolderGrySkryptow = Stan.FolderGry;
                PrzerobkaModu.FolderyModow.Clear();
                foreach (var f in new[] { gamePaths.WorkshopModsPath, gamePaths.AppDataModsPath, gamePaths.FilesModsPath })
                    if (!string.IsNullOrEmpty(f)) PrzerobkaModu.FolderyModow.Add(f);
                Stan.Log("Numery obiektów → uint; postacie w ruchu: limit " + Postacie.Limit + "; przeróbka gry " + (int)(DateTime.Now - start).TotalMilliseconds + " ms, miejsc " + klucze.Count);
                logger.Info("Limity Bez Granic: numery obiektów ushort → uint");
            }
            catch (Exception e)
            {
                Stan.Klucze = null; // mody zostaną przywrócone do oryginałów
                PrzerobkaModu.KluczeSkryptow = null;
                Stan.ICities = null;
                Stan.Log("BŁĄD przeróbki gry: " + e);
                logger.Error("Limity Bez Granic: " + e);
                throw; // PatchLoader zostawi wtedy oryginalny Assembly-CSharp
            }
            return assemblyDefinition;
        }
    }

    // 1b) ICities: wersja przerobiona razem z grą w PatchGry (PatchLoader ładuje zestawy dopiero po wszystkich łatkach).
    public sealed class PatchICities : IPatch
    {
        public int PatchOrderAsc => 1002;
        // Bez zgody: cel Assembly-CSharp (no-op), żeby PatchLoader nie wczytywał osobno ICities. Ze zgodą: prawdziwa wersja
        // ICities z dysku (wpis z inną wersją PatchLoader traktuje jako osobny zestaw).
        public AssemblyToPatch PatchTarget
        {
            get
            {
                try
                {
                    var dane = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colossal Order\\Cities_Skylines");
                    var zgoda = Path.Combine(dane, Stan.NazwaPlikuZgody);
                    if (!Stan.ModWlaczony || !File.Exists(zgoda) || !File.ReadAllText(zgoda).Trim().Equals("tak", StringComparison.OrdinalIgnoreCase))
                        return new AssemblyToPatch("Assembly-CSharp", new Version(0, 0, 0, 0));
                    var ic = Path.Combine(Directory.GetCurrentDirectory(), "Cities_Data\\Managed\\ICities.dll");
                    var wersja = File.Exists(ic) ? System.Reflection.AssemblyName.GetAssemblyName(ic).Version : new Version(0, 0, 0, 0);
                    return new AssemblyToPatch("ICities", wersja);
                }
                catch { return new AssemblyToPatch("Assembly-CSharp", new Version(0, 0, 0, 0)); }
            }
        }

        public AssemblyDefinition Execute(AssemblyDefinition assemblyDefinition, ILogger logger, string patcherWorkingPath, IPaths gamePaths)
        {
            // Przeróbka W MIEJSCU zestawu przekazanego przez PatchLoader (podmiana na inny obiekt psuła wczytywanie
            // przerobionych zestawów – gra dostawała oryginalny ColossalManaged).
            if (Stan.Analiza == null || assemblyDefinition.Name.Name != "ICities") return assemblyDefinition;
            var pi = new PrzerabiaczId(assemblyDefinition.MainModule, Stan.Analiza);
            pi.Wykonaj();
            foreach (var r in pi.Raport) Stan.Log("ICities: " + r);
            foreach (var b in pi.Bledy) Stan.Log("ICities ! " + b);
            return assemblyDefinition;
        }
    }

    // 2) Mody: gra (przez Skyve) używa oryginalnego ColossalManaged, więc wczytywania modów nie da się przechwycić w pamięci.
    //    Za zgodą gracza przerobione DLL modów zapisujemy w miejsce oryginałów (oryginał obok jako *.dll.lbg_oryginal),
    //    a bez zgody albo gdy przeróbka gry się nie udała – przywracamy oryginały. Spis podmienionych: LimityBezGranic_podmienione.txt.
    //    (Cel ColossalManaged służy tylko do uruchomienia tej łatki po PatchGry – sam zestaw zostaje bez zmian.)
    public sealed class PatchModow : IPatch
    {
        // Na samym początku (przed Skyve i FPS Booster): później ich łatki trzymają otwarte DLL modów (TMPE.API.dll,
        // UnifiedUILib.dll…) i zapis kończył się „Sharing violation” – mod zostawał w połowie przerobiony.
        // Cel Assembly-CSharp (bez zmian), NIE ColossalManaged („ColossalManaged 0.0.0.0” PatchLoader wczytywał osobno z dysku).
        public int PatchOrderAsc => -1000;
        public AssemblyToPatch PatchTarget => new AssemblyToPatch("Assembly-CSharp", new Version(0, 0, 0, 0));

        private const string Kopia = ".lbg_oryginal";

        public AssemblyDefinition Execute(AssemblyDefinition assemblyDefinition, ILogger logger, string patcherWorkingPath, IPaths gamePaths)
        {
            Stan.PlikLogu = Path.Combine(gamePaths.LogsPath, "LimityBezGranic.Patch.log");
            try { File.WriteAllText(Stan.PlikLogu, ""); } catch { }
            if (!Stan.ModWlaczony) Stan.Log("Mod wyłączony (" + Stan.PowodWylaczenia + ") – gra i mody bez zmian.");
            try
            {
                var spisPlik = Path.Combine(gamePaths.AppDataPath, "LimityBezGranic_podmienione.txt");
                var spis = WczytajSpis(spisPlik);
                // Stary folder podręczny z wcześniejszych wersji.
                try { var stary = Path.Combine(gamePaths.AppDataPath, "LimityBezGranic_przerobione"); if (Directory.Exists(stary)) Directory.Delete(stary, true); } catch { }
                bool podmieniac = Stan.Zgoda(gamePaths);
                var nowy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (podmieniac)
                {
                    // Pamięć przerobionych DLL: jeśli gra, łatka i oryginały wszystkich modów są takie same jak przy
                    // poprzednim starcie, podkładamy zapamiętane przeróbki (sekunda zamiast analizy gry i przeróbki modów).
                    var start = DateTime.Now;
                    var oryginaly = ZbierzOryginaly(gamePaths, spis);
                    var klucz = KluczPamieci(gamePaths, oryginaly);
                    var zPamieci = ZPamieci(gamePaths, klucz, oryginaly);
                    if (zPamieci != null)
                    {
                        nowy = zPamieci;
                        Stan.Log("Mody: z pamięci " + nowy.Count + " DLL w " + (int)(DateTime.Now - start).TotalMilliseconds + " ms");
                    }
                    else if (Analizuj(gamePaths))
                    {
                        przerobione.Clear();
                        nowy = Podmien(oryginaly, spis);
                        Zapamietaj(gamePaths, klucz, nowy);
                    }
                    else podmieniac = false;
                }
                // Wszystko, co było podmienione, a teraz nie jest – przywracamy. Nieudane zostają w spisie.
                var zostaja = new Dictionary<string, string>(nowy, StringComparer.OrdinalIgnoreCase);
                foreach (var kv in spis)
                    if (!nowy.ContainsKey(kv.Key) && !Przywroc(kv.Key, kv.Value)) zostaja[kv.Key] = kv.Value;
                // Converted files missing from the list (lost, emptied or restored by hand) but still with our backup next to
                // them. They used to stay converted, and an unconverted game failed on them with MissingFieldException.
                foreach (var d in ConvertedFiles(gamePaths))
                {
                    if (nowy.ContainsKey(d) || spis.ContainsKey(d)) continue;
                    // Without the list only the file times tell our conversion from a newer version of the mod. When they do
                    // not say "ours", both files stay: deleting the backup could lose the only original.
                    if (File.Exists(d) && !NaszaPrzerobka(d, null)) { Stan.Log("Backup without a list entry, the DLL does not look like our conversion - both left alone: " + d); continue; }
                    if (!Przywroc(d, null)) zostaja[d] = "?";
                }
                File.WriteAllLines(spisPlik, zostaja.Select(kv => kv.Key + "|" + kv.Value).ToArray());
                Stan.Log(podmieniac ? "Mody: podmienionych DLL " + nowy.Count : "Mody: oryginały przywrócone (" + spis.Count + ")");
            }
            catch (Exception e) { Stan.Log("BŁĄD podmiany modów: " + e); }
            return assemblyDefinition;
        }

        // Analiza gry i ICities z dysku – tylko do kluczy dla przeróbki modów (grę przerabia potem PatchGry na zestawie PatchLoadera).
        private static bool Analizuj(IPaths gamePaths)
        {
            try
            {
                var start = DateTime.Now;
                var resolver = new DefaultAssemblyResolver();
                resolver.AddSearchDirectory(gamePaths.ManagedFolderPath);
                var rp = new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate };
                var gra = AssemblyDefinition.ReadAssembly(Path.Combine(gamePaths.ManagedFolderPath, "Assembly-CSharp.dll"), rp).MainModule;
                var ic = AssemblyDefinition.ReadAssembly(Path.Combine(gamePaths.ManagedFolderPath, "ICities.dll"), rp).MainModule;
                AnalizaId a = null;
                string plik = null, odcisk = null;
                try
                {
                    var folderPamieci = Path.Combine(gamePaths.AppDataPath, "LimityBezGranic_pamiec_gry");
                    Directory.CreateDirectory(folderPamieci);
                    plik = Path.Combine(folderPamieci, "analiza_dysk.bin");
                    odcisk = PamiecAnalizy.Odcisk(typeof(Stan).Assembly.ManifestModule.ModuleVersionId.ToString(), gra, ic);
                    a = PamiecAnalizy.Wczytaj(plik, odcisk, Obiekty.NowaAnaliza, gra, ic);
                }
                catch (Exception e) { a = null; Stan.Log("Mody: pamięć analizy nieużyta (" + e.Message + ")"); }
                if (a == null)
                {
                    a = Obiekty.AnalizujGre(gra, ic);
                    try { if (plik != null && odcisk != null) PamiecAnalizy.Zapisz(plik, odcisk, a, gra, ic); }
                    catch (Exception e) { Stan.Log("Mody: nie zapisano pamięci analizy: " + e.Message); try { File.Delete(plik); } catch { } }
                }
                var klucze = new HashSet<string>(a.SlotyId());
                klucze.Remove(AnalizaId.Korzen);
                PrzerobkaModu.NowaAnaliza = Obiekty.NowaAnaliza;
                PrzerobkaModu.NazwyLatek = Obiekty.NazwyParametrow(a, gra, ic);
                PrzerobkaModu.NazwyZwrotowLatek = Obiekty.NazwyZwrotow(a, gra, ic);
                PrzerobkaModu.TypyLatek = new HashSet<string>(Obiekty.Typy);
                PrzerobkaModu.FolderyModow.Clear();
                foreach (var f in new[] { gamePaths.WorkshopModsPath, gamePaths.AppDataModsPath, gamePaths.FilesModsPath })
                    if (!string.IsNullOrEmpty(f)) PrzerobkaModu.FolderyModow.Add(f);
                Stan.Klucze = klucze;
                Stan.Podwojne = new HashSet<string>(a.PodwojneUzyte);
                Stan.FolderGry = gamePaths.ManagedFolderPath;
                PrzerobkaModu.KluczeSkryptow = klucze; PrzerobkaModu.PodwojneSkryptow = Stan.Podwojne; PrzerobkaModu.FolderGrySkryptow = Stan.FolderGry;
                Stan.Log("Mody: analiza gry z dysku " + (int)(DateTime.Now - start).TotalMilliseconds + " ms, miejsc " + klucze.Count);
                return true;
            }
            catch (Exception e) { Stan.Log("BŁĄD analizy gry dla modów: " + e); return false; }
        }

        private static Dictionary<string, string> WczytajSpis(string plik)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(plik)) return d;
            foreach (var l in File.ReadAllLines(plik))
            {
                int k = l.LastIndexOf('|');
                if (k > 0) d[l.Substring(0, k)] = l.Substring(k + 1);
            }
            return d;
        }

        private static string Skrot(byte[] b)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(b)).Replace("-", "");
        }

        // Czy plik obok kopii to nasza przeróbka. Najpierw skrót ze spisu; gdy się nie zgadza (błąd 1.0.15: spis i plik
        // rozjechane), czas zapisu: przeróbkę zapisujemy zaraz po kopii, więc różnią się o sekundy. Nowa wersja ze Steama
        // albo oryginał przywrócony ręcznie z kopii zapasowej ma czas wyraźnie inny.
        internal static bool NaszaPrzerobka(string sciezka, string skrot)
        {
            var kopia = sciezka + Kopia;
            if (!File.Exists(sciezka) || !File.Exists(kopia)) return false;
            if (skrot != null && Skrot(File.ReadAllBytes(sciezka)) == skrot) return true;
            var roznica = File.GetLastWriteTimeUtc(sciezka) - File.GetLastWriteTimeUtc(kopia);
            return roznica >= TimeSpan.FromSeconds(-5) && roznica <= TimeSpan.FromMinutes(2);
        }

        // Przywraca oryginał z kopii, jeśli plik to nadal nasza przeróbka (Steam mógł go już podmienić na nowy oryginał –
        // wtedy kopię tylko usuwamy). true = sprawa zamknięta, wpis może zniknąć ze spisu; false = kopia zostaje, wpis też,
        // spróbujemy przy następnym starcie. Wcześniej kopia była kasowana zawsze, nawet gdy pliku nie przywrócono.
        private static bool Przywroc(string sciezka, string skrotPrzerobionego)
        {
            try
            {
                var kopia = sciezka + Kopia;
                if (!File.Exists(kopia)) return true;
                if (!File.Exists(sciezka) || NaszaPrzerobka(sciezka, skrotPrzerobionego))
                {
                    File.Copy(kopia, sciezka, true);
                    Stan.Log("Przywrócono: " + sciezka);
                }
                else Stan.Log("Plik to już inna wersja (aktualizacja ze Steama) – zostaje, usuwam starą kopię: " + sciezka);
                File.Delete(kopia);
                return true;
            }
            catch (Exception e) { Stan.Log("BŁĄD przywracania " + sciezka + " (kopia zostaje, ponowię przy starcie): " + e.Message); return false; }
        }

        // Every mod DLL that has our backup (*.dll.lbg_oryginal) next to it.
        private static List<string> ConvertedFiles(IPaths gamePaths)
        {
            var found = new List<string>();
            foreach (var root in new[] { gamePaths.WorkshopModsPath, gamePaths.AppDataModsPath, gamePaths.FilesModsPath })
            {
                try
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    foreach (var folder in Directory.GetDirectories(root))
                        foreach (var k in Directory.GetFiles(folder, "*.dll" + Kopia, SearchOption.TopDirectoryOnly))
                            found.Add(k.Substring(0, k.Length - Kopia.Length));
                }
                catch (Exception e) { Stan.Log("BŁĄD szukania kopii w " + root + ": " + e.Message); }
            }
            return found;
        }

        // Oryginalne bajty DLL modów, folder po folderze: z kopii, jeśli plik to nasza wcześniejsza przeróbka;
        // inaczej sam plik (nowy lub zaktualizowany mod).
        private static List<KeyValuePair<string, List<KeyValuePair<string, byte[]>>>> ZbierzOryginaly(IPaths gamePaths, Dictionary<string, string> spis)
        {
            var wynik = new List<KeyValuePair<string, List<KeyValuePair<string, byte[]>>>>();
            foreach (var baza in new[] { gamePaths.WorkshopModsPath, gamePaths.AppDataModsPath, gamePaths.FilesModsPath })
            {
                if (string.IsNullOrEmpty(baza) || !Directory.Exists(baza)) continue;
                foreach (var folder in Directory.GetDirectories(baza))
                {
                    var pliki = new List<KeyValuePair<string, byte[]>>();
                    // Sama kopia bez pliku (DLL usunięty albo przemianowany po awaryjnym zamknięciu gry): najpierw przywracamy
                    // oryginał, żeby mod też został przerobiony. Wcześniej był pomijany, a przywracany dopiero po przeróbce –
                    // gra wczytywała go nieprzerobionego (np. „Field VehicleManager.m_parkedVehicles not found” co klatkę).
                    foreach (var k in Directory.GetFiles(folder, "*.dll" + Kopia, SearchOption.TopDirectoryOnly))
                    {
                        var d = k.Substring(0, k.Length - Kopia.Length);
                        if (File.Exists(d)) continue;
                        try { File.Copy(k, d, false); File.Delete(k); Stan.Log("Przywrócono przed przeróbką (brak pliku, była tylko kopia): " + d); }
                        catch (Exception e) { Stan.Log("BŁĄD przywracania przed przeróbką " + d + ": " + e.Message); }
                    }
                    foreach (var d in Directory.GetFiles(folder, "*.dll", SearchOption.TopDirectoryOnly))
                    {
                        var n = Path.GetFileName(d);
                        if (n.StartsWith("0Harmony") || n.StartsWith("CitiesHarmony") || n.StartsWith("Mono.") || n.StartsWith("System.")) continue;
                        var bajty = File.ReadAllBytes(d);
                        var kopia = d + Kopia;
                        // Także bez wpisu w spisie: przeróbka wzięta za oryginał nadpisałaby kopię i oryginał przepadłby.
                        spis.TryGetValue(d, out var s);
                        if (NaszaPrzerobka(d, s)) bajty = File.ReadAllBytes(kopia);
                        pliki.Add(new KeyValuePair<string, byte[]>(d, bajty));
                    }
                    if (pliki.Count > 0) wynik.Add(new KeyValuePair<string, List<KeyValuePair<string, byte[]>>>(folder, pliki));
                }
            }
            return wynik;
        }

        // ---------- Pamięć przerobionych DLL ----------
        // Klucz: wersja łatki (MVID), pliki gry, z którymi przerabiamy, oraz ścieżki i skróty oryginałów WSZYSTKICH modów
        // (przeróbka modu zależy też od innych modów). Każda zmiana któregoś z nich = przeróbka od nowa.
        private static readonly Dictionary<string, byte[]> przerobione = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private static string FolderPamieci(IPaths p) => Path.Combine(p.AppDataPath, "LimityBezGranic_pamiec");

        private static string KluczPamieci(IPaths gamePaths, List<KeyValuePair<string, List<KeyValuePair<string, byte[]>>>> oryginaly)
        {
            var sb = new System.Text.StringBuilder("v1|" + typeof(Stan).Assembly.ManifestModule.ModuleVersionId + "\n");
            foreach (var n in new[] { "Assembly-CSharp.dll", "ICities.dll", "ColossalManaged.dll" })
            {
                var f = Path.Combine(gamePaths.ManagedFolderPath, n);
                sb.Append(n).Append('|').Append(File.Exists(f) ? Skrot(File.ReadAllBytes(f)) : "-").Append('\n');
            }
            foreach (var folder in oryginaly)
                foreach (var p in folder.Value)
                    sb.Append(p.Key).Append('|').Append(Skrot(p.Value)).Append('\n');
            return Skrot(System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
        }

        // Podkłada zapamiętane przeróbki. null = brak pamięci, inny klucz albo błąd (wtedy wszystko cofnięte – pełna przeróbka).
        private static Dictionary<string, string> ZPamieci(IPaths gamePaths, string klucz, List<KeyValuePair<string, List<KeyValuePair<string, byte[]>>>> oryginaly)
        {
            var folder = FolderPamieci(gamePaths);
            var indeks = Path.Combine(folder, "indeks.txt");
            try
            {
                if (!File.Exists(indeks)) return null;
                var linie = File.ReadAllLines(indeks);
                if (linie.Length == 0 || linie[0] != klucz) { Stan.Log("Mody: pamięć nieaktualna (zmiana gry, łatki albo modów) – przeróbka od nowa"); return null; }
                var oryg = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in oryginaly) foreach (var p in f.Value) oryg[p.Key] = p.Value;
                var wpisy = new List<string[]>();
                for (int i = 1; i < linie.Length; i++)
                {
                    var c = linie[i].Split('|');
                    if (c.Length != 3 || !oryg.ContainsKey(c[0])) return null;
                    var plik = Path.Combine(folder, c[2]);
                    if (!File.Exists(plik)) return null;
                    wpisy.Add(c);
                }
                var nowy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var c in wpisy)
                    {
                        var bajty = File.ReadAllBytes(Path.Combine(folder, c[2]));
                        if (Skrot(bajty) != c[1]) throw new IOException("uszkodzony plik pamięci " + c[2]);
                        File.WriteAllBytes(c[0] + Kopia, oryg[c[0]]);
                        File.WriteAllBytes(c[0], bajty);
                        nowy[c[0]] = c[1];
                    }
                    return nowy;
                }
                catch (Exception e)
                {
                    Stan.Log("Mody: pamięć nie zadziałała (" + e.Message + ") – cofam i przerabiam od nowa");
                    foreach (var p in nowy.Keys)
                        try { File.WriteAllBytes(p, oryg[p]); File.Delete(p + Kopia); } catch { }
                    return null;
                }
            }
            catch (Exception e) { Stan.Log("Mody: błąd odczytu pamięci: " + e.Message); return null; }
        }

        private static void Zapamietaj(IPaths gamePaths, string klucz, Dictionary<string, string> nowy)
        {
            var folder = FolderPamieci(gamePaths);
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.CreateDirectory(folder);
                var linie = new List<string> { klucz };
                foreach (var kv in nowy)
                {
                    if (!przerobione.TryGetValue(kv.Key, out var bajty)) continue;
                    var nazwa = Skrot(System.Text.Encoding.UTF8.GetBytes(kv.Key.ToLowerInvariant())) + ".dll";
                    File.WriteAllBytes(Path.Combine(folder, nazwa), bajty);
                    linie.Add(kv.Key + "|" + kv.Value + "|" + nazwa);
                }
                File.WriteAllLines(Path.Combine(folder, "indeks.txt"), linie.ToArray());
                Stan.Log("Mody: zapamiętano " + (linie.Count - 1) + " przerobionych DLL");
            }
            catch (Exception e)
            {
                Stan.Log("Mody: nie udało się zapisać pamięci: " + e.Message);
                try { Directory.Delete(folder, true); } catch { }
            }
        }

        // GitHub #16: mod wołający inny mod musi mieć te same szerokości numerów, jakie tamten dostał po przeróbce.
        private static void UzgodnijMiedzyModami(List<KeyValuePair<string, List<KeyValuePair<string, byte[]>>>> oryginaly, Dictionary<string, Dictionary<string, PrzerobkaModu.Wynik>> wszystkie)
        {
            try
            {
                var pliki = new List<KeyValuePair<string, byte[]>>();
                foreach (var f in oryginaly)
                    foreach (var p in f.Value)
                    {
                        PrzerobkaModu.Wynik w = null;
                        if (wszystkie.TryGetValue(f.Key, out var ww)) ww.TryGetValue(p.Key, out w);
                        pliki.Add(new KeyValuePair<string, byte[]>(p.Key, w?.Bajty ?? p.Value));
                    }
                var raport = new List<string>(); var niezgodne = new List<string>();
                var zmienione = CrossModReferences.Align(pliki, raport, niezgodne);
                foreach (var ww in wszystkie.Values)
                    foreach (var kv in ww)
                        if (zmienione.TryGetValue(kv.Key, out var bajty)) kv.Value.Bajty = bajty;
                foreach (var r in raport) Stan.Log("Między modami: " + r);
                foreach (var n in niezgodne) Stan.Log("Między modami ! " + n);
            }
            catch (Exception e) { Stan.Log("BŁĄD uzgadniania wywołań między modami (mody jak bez tego kroku): " + e); }
        }

        private static Dictionary<string, string> Podmien(List<KeyValuePair<string, List<KeyValuePair<string, byte[]>>>> oryginaly, Dictionary<string, string> spis)
        {
            var nowy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var start = DateTime.Now;
            // Najpierw przeróbka wszystkich modów w pamięci, potem uzgodnienie wywołań MIĘDZY modami, na końcu zapis na dysk.
            var wszystkie = new Dictionary<string, Dictionary<string, PrzerobkaModu.Wynik>>();
            foreach (var wpis in oryginaly)
            {
                try { wszystkie[wpis.Key] = PrzerobkaModu.PrzerobWiele(wpis.Value, wpis.Key, Stan.FolderGry, Stan.Klucze, Stan.Podwojne); }
                catch (Exception e) { Stan.Log("BŁĄD folderu " + wpis.Key + ": " + e.Message); }
            }
            UzgodnijMiedzyModami(oryginaly, wszystkie);
            foreach (var wpis in oryginaly)
            {
                {
                    var folder = wpis.Key;
                    var pliki = wpis.Value;
                    if (!wszystkie.TryGetValue(folder, out var wyniki)) continue;
                    // Cały folder albo nic: jeśli któregoś DLL nie da się zapisać, zapisane w tym folderze wracają do oryginałów
                    // (mod w połowie przerobiony nie ładuje klas – np. TrafficManager.dll bez TMPE.API.dll).
                    var zapisane = new List<string>();
                    bool blad = false;
                    foreach (var kv in wyniki)
                    {
                        foreach (var b in kv.Value.Bledy) Stan.Log("  ! " + kv.Key + ": " + b);
                        if (kv.Value.Bajty == null || blad) continue;
                        try
                        {
                            var oryginal = pliki.First(p => p.Key == kv.Key).Value;
                            File.WriteAllBytes(kv.Key + Kopia, oryginal);
                            File.WriteAllBytes(kv.Key, kv.Value.Bajty);
                            zapisane.Add(kv.Key);
                            nowy[kv.Key] = Skrot(kv.Value.Bajty);
                            przerobione[kv.Key] = kv.Value.Bajty;
                            Stan.Log("Mod przerobiony: " + kv.Key + " – " + string.Join(" | ", kv.Value.Raport.ToArray()));
                        }
                        catch (Exception e) { Stan.Log("BŁĄD zapisu " + kv.Key + ": " + e.Message); blad = true; }
                    }
                    if (blad)
                    {
                        foreach (var z in zapisane)
                        {
                            try { File.Copy(z + Kopia, z, true); File.Delete(z + Kopia); } catch (Exception e) { Stan.Log("BŁĄD wycofania " + z + ": " + e.Message); }
                            nowy.Remove(z);
                            przerobione.Remove(z);
                        }
                        Stan.Log("UWAGA: folder " + folder + " zostaje w oryginale (nie wszystkie DLL dało się zapisać) – ten mod może nie działać w pełnym trybie.");
                    }
                }
            }
            Stan.Log("Przeróbka modów: " + nowy.Count + " DLL w " + (int)(DateTime.Now - start).TotalMilliseconds + " ms");
            return nowy;
        }
    }
}
