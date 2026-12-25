extern alias cecil;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LimityBezGranic;
using cecil::Mono.Cecil;
using cecil::Mono.Cecil.Cil;
using Code = cecil::Mono.Cecil.Cil.Code;

// Testy offline moda Limity Bez Granic (etap 3: budynki, odcinki, węzły, bloki stref, uchwyty RenderManagera).
// 1. Prawdziwy transpiler moda na oryginalnym IL każdej łatanej metody: każda reguła musi coś trafić.
// 2. Pokrycie: każde miejsce w grze, gdzie stała limitu działa jako rozmiar/zakres/uchwyt, musi być objęte regułą
//    (wyjątki opisane w liście Dozwolone).
// 3. Powiększanie tablic Array16 i rezerwacja numeru 65 535.
// 4. Układ uchwytów i rozmiar tekstury kolorów.
internal static class Program
{
    private const string Managed = @"F:\SteamLibrary\steamapps\common\Cities_Skylines\Cities_Data\Managed";
    private static int bledy;

    private static int Main()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string plik = Path.Combine(Managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(plik) ? Assembly.LoadFrom(plik) : null;
        };
        try
        {
            Uruchom();
        }
        catch (Exception e)
        {
            Blad("Wyjątek: " + e);
        }
        Console.WriteLine();
        Console.WriteLine(bledy == 0 ? "WYNIK: WSZYSTKIE TESTY ZALICZONE" : "WYNIK: BŁĘDY: " + bledy);
        return bledy == 0 ? 0 : 1;
    }

    private static void Blad(string tekst)
    {
        bledy++;
        Console.WriteLine("  BŁĄD: " + tekst);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Uruchom()
    {
        var komunikaty = new List<KeyValuePair<string, bool>>();
        Log.Zbieracz = (t, b) => komunikaty.Add(new KeyValuePair<string, bool>(t, b));
        Latki.TrybTestu = true;
        if (Environment.GetEnvironmentVariable("LBG_IL") is string pokaz)
        {
            Console.WriteLine(typeof(BuildingManager).Assembly.GetName().Name);
            foreach (var m in Latki.Metody(pokaz))
            {
                Console.WriteLine("== " + m);
                foreach (var i in PatchProcessor.GetOriginalInstructions(m)) Console.WriteLine("   " + i.opcode + " " + i.operand + " [" + i.operand?.GetType().Name + "]");
            }
            return;
        }
        // 81 Tiles 2 „włączony”: jego DLL ładujemy, żeby łatki zgodności trafiły w prawdziwy kod.
        // W pełnym trybie na dysku leży przerobiona wersja moda (pasuje do przerobionej gry); testy działają na oryginalnej
        // grze, więc bierzemy oryginał z kopii.
        string kopia = Plik81Tiles + ".lbg_oryginal";
        if (File.Exists(kopia)) Assembly.Load(File.ReadAllBytes(kopia)); else Assembly.LoadFrom(Plik81Tiles);
        Latki.ZestawyTestowe.Add("EightyOne2");
        Drzewa.Zastosuj();
        DuzeLimity.Zastosuj();
        Siatka.Zastosuj();
        foreach (var k in komunikaty.Where(k => k.Value)) Blad("Rejestracja: " + k.Key);
        Console.WriteLine("Aktywne: budynki=" + Siatka.Budynki + " odcinki=" + Siatka.Odcinki + " węzły=" + Siatka.Wezly + " bloki=" + Siatka.Bloki);

        TestTranspilera(komunikaty);
        TestPokrycia();
        TestTablic();
        TestIndeksowTmpe();
        TestUchwytow();
        TestLicznikow();
        Test81Tiles();
        TestRozmiarowZapisu();
    }

    // ---------- 7. Rozmiar tablic zapisany w mieście ----------
    private static void TestRozmiarowZapisu()
    {
        Console.WriteLine();
        Console.WriteLine("[7] Znaczniki rozmiaru w zapisie");
        const string mcu = "User/More CitizenUnits x2";
        void Sprawdz(string opis, uint jest, uint ma) { if (jest != ma) Blad(opis + ": " + jest + " zamiast " + ma); }
        var s = new Dictionary<string, bool>();
        Sprawdz("pusty zapis", RozmiarZapisu.Odczytaj(s, "Jednostki", 524288, mcu, 1048576), 524288);
        s["User/Limity Bez Granic"] = true; // ogólny klucz z v0.1/v0.2 – nie mówi nic o rozmiarze
        Sprawdz("ogólny klucz moda", RozmiarZapisu.Odczytaj(s, "Mieszkancy", 1048576, null, 0), 1048576);
        s[mcu] = true; // zapis z More CitizenUnits albo z v0.1/v0.2 tego moda
        Sprawdz("zapis x2", RozmiarZapisu.Odczytaj(s, "Jednostki", 524288, mcu, 1048576), 1048576);
        RozmiarZapisu.Ustaw(s, "Jednostki", 4194304, 524288, mcu, 1048576);
        Sprawdz("po zapisie 4M", RozmiarZapisu.Odczytaj(s, "Jednostki", 524288, mcu, 1048576), 4194304);
        if (s.ContainsKey(mcu)) Blad("Klucz More CitizenUnits został przy rozmiarze 4M (tamten mod źle by wczytał)");
        RozmiarZapisu.Ustaw(s, "Jednostki", 1048576, 524288, mcu, 1048576);
        if (!s.ContainsKey(mcu)) Blad("Brak klucza More CitizenUnits przy rozmiarze x2");
        if (s.Keys.Count(k => k.StartsWith("User/Limity Bez Granic/Jednostki ")) != 1) Blad("Kilka znaczników rozmiaru naraz");
        RozmiarZapisu.Ustaw(s, "Mieszkancy", 1048576, 1048576, null, 0);
        Sprawdz("rozmiar gry bez znacznika", RozmiarZapisu.Odczytaj(s, "Mieszkancy", 1048576, null, 0), 1048576);
        Console.WriteLine("  odczyt/zapis rozmiarów: OK jeśli brak błędów powyżej");
        Console.WriteLine("  limity: mieszkańcy " + DuzeLimity.Mieszkancy.Maks + ", jednostki " + DuzeLimity.Jednostki.Maks + ", ścieżki " + DuzeLimity.Sciezki.Maks + ", pasy " + DuzeLimity.Pasy.Maks + (DuzeLimity.Pasy.Aktywny ? "" : " (pasy NIEAKTYWNE)"));
    }

    private const string Plik81Tiles = @"F:\SteamLibrary\steamapps\workshop\content\255710\2862121823\EightyOne2.dll";

    // ---------- 6. Zgodność z 81 Tiles 2 ----------
    // Każde 32 768 w kodzie 81 Tiles, które dotyczy numeru węzła (porcja symulacji lub kontrola m_node), musi zostać
    // podmienione; pętle zapisu grup węzłów (licznik < 32 768) muszą zostać bez zmian.
    private static void Test81Tiles()
    {
        Console.WriteLine();
        Console.WriteLine("[6] Zgodność z 81 Tiles 2");
        if (!Siatka.Wezly) Blad("Węzły nie są aktywne przy 81 Tiles 2");
        var zestaw = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "EightyOne2");
        int podmienione = 0, petle = 0;
        foreach (var typ in zestaw.GetTypes())
            foreach (var m in typ.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (m.IsAbstract || m.IsGenericMethodDefinition) continue;
                List<CodeInstruction> przed;
                try { przed = PatchProcessor.GetOriginalInstructions(m); } catch { continue; }
                var po = Latki.Reguly.ContainsKey(m) ? Latki.TranspilerStalych(m, przed.Select(i => i.Clone()).ToList()).ToList() : przed;
                for (int i = 0; i < przed.Count; i++)
                {
                    if (przed[i].opcode != System.Reflection.Emit.OpCodes.Ldc_I4 || !(przed[i].operand is int w) || w != 32768) continue;
                    var nast = i + 1 < przed.Count ? przed[i + 1].opcode : System.Reflection.Emit.OpCodes.Nop;
                    var poprz = i > 0 ? przed[i - 1].opcode : System.Reflection.Emit.OpCodes.Nop;
                    bool wezel = nast == System.Reflection.Emit.OpCodes.Mul ||
                                 poprz == System.Reflection.Emit.OpCodes.Ldfld && przed[i - 1].operand is FieldInfo f && f.Name == "m_node";
                    bool petla = (poprz.Name.StartsWith("ldloc")) && Latki.JestPorownaniem(nast);
                    int nowa = (int)po[i].operand;
                    string gdzie = typ.Name + "." + m.Name;
                    if (wezel && nowa != 65536) Blad("81 Tiles: niepodmieniony numer węzła w " + gdzie);
                    if (wezel && nowa == 65536) podmienione++;
                    if (petla && nowa != 32768) Blad("81 Tiles: zmieniona pętla zapisu w " + gdzie + " (zepsułaby format zapisu)");
                    if (petla && nowa == 32768) petle++;
                }
            }
        Console.WriteLine("  podmienionych miejsc węzłów: " + podmienione + ", pętli zapisu zostawionych: " + petle);
        if (podmienione < 5) Blad("81 Tiles: za mało podmian (" + podmienione + ")");
    }

    // ---------- 5. Pętle z licznikiem ushort w edytorze assetów ----------
    private static void TestLicznikow()
    {
        Console.WriteLine();
        Console.WriteLine("[5] Pętle ushort < m_size (edytor assetów)");
        if (Siatka.MetodyLicznikow.Count == 0) Blad("Nie znaleziono metod z pętlą po m_size");
        foreach (var m in Siatka.MetodyLicznikow)
        {
            var przed = PatchProcessor.GetOriginalInstructions(m);
            var po = Siatka.TranspilerLicznikow(przed).ToList();
            int wstawione = po.Count(i => i.operand is MethodInfo mi && mi.Name == "Ogranicz");
            Console.WriteLine("  " + Latki.Opis(m) + ": wstawiono ograniczeń " + wstawione);
            if (wstawione == 0) Blad("Brak ograniczenia w " + Latki.Opis(m));
        }
        if (Siatka.Ogranicz(65536u) != 65535u || Siatka.Ogranicz(32768u) != 32768u) Blad("Ogranicz()");
    }

    // ---------- 1. Transpiler ----------
    private static void TestTranspilera(List<KeyValuePair<string, bool>> komunikaty)
    {
        Console.WriteLine();
        Console.WriteLine("[1] Transpiler na oryginalnym IL");
        int metod = 0, podmian = 0;
        var grupy = new SortedDictionary<string, int>();
        foreach (var para in Latki.Reguly)
        {
            var metoda = para.Key;
            komunikaty.Clear();
            List<CodeInstruction> przed;
            try
            {
                przed = PatchProcessor.GetOriginalInstructions(metoda);
            }
            catch (Exception e)
            {
                Blad("Nie można odczytać IL " + Latki.Opis(metoda) + ": " + e.Message);
                continue;
            }
            var wartosciPrzed = przed.Select(i => i.operand is int w && i.opcode == System.Reflection.Emit.OpCodes.Ldc_I4 ? (int?)w : null).ToList();
            var po = Latki.TranspilerStalych(metoda, przed).ToList();
            if (po.Count != wartosciPrzed.Count) Blad("Zmieniła się liczba instrukcji w " + Latki.Opis(metoda));
            int zmian = 0;
            for (int i = 0; i < po.Count && i < wartosciPrzed.Count; i++)
                if (wartosciPrzed[i] != null && po[i].operand is int w2 && w2 != wartosciPrzed[i].Value)
                {
                    zmian++;
                    if (!para.Value.Any(r => r.Skad == wartosciPrzed[i].Value && r.Dokad == w2))
                        Blad("Nieoczekiwana podmiana " + wartosciPrzed[i] + "→" + w2 + " w " + Latki.Opis(metoda));
                }
            foreach (var k in komunikaty.Where(k => k.Value)) Blad(k.Key);
            // Przeciążenia: wystarczy, że stała jest w którymkolwiek z nich.
            string grupa = Latki.Opis(metoda);
            grupy[grupa] = (grupy.TryGetValue(grupa, out int g) ? g : 0) + zmian;
            metod++;
            podmian += zmian;
        }
        foreach (var g in grupy.Where(g => g.Value == 0)) Blad("Zero podmian we wszystkich przeciążeniach " + g.Key);
        Console.WriteLine("  metod: " + metod + " (grup przeciążeń: " + grupy.Count + "), podmienionych stałych: " + podmian);
    }

    // ---------- 2. Pokrycie ----------
    private static readonly string[] Pola = { "m_buildings", "m_segments", "m_nodes", "m_blocks", "m_citizens" };
    private static readonly string[] Render = { "RequireInstance", "UpdateInstance", "GetInstanceIndex", "ReleaseInstance", "GetColorLocation" };

    // Świadomie pominięte miejsca (metoda zawiera, powód).
    private static readonly Dictionary<string, string> Dozwolone = new Dictionary<string, string>
    {
        { "/Data::Deserialize", "gałęzie starych wersji zapisu (stałe sprzed powiększenia limitów w grze)" },
        { "/Data::Serialize", "prąd/woda zapisują 32 768 węzłów – format gry, reszta odbudowuje się w symulacji" },
        { "DeveloperUI", "narzędzia deweloperskie" },
        { "FixedMath::", "kąty, nie limity" },
        { "RenderManager::ResizeInstanceBuffer", "limit instancji renderowania (indeks ushort), nie obiektów" },
        { "RenderManager::Awake", "tablica uchwytów podmieniana w całości" },
        { "RenderManager::.cctor", "rozmiar tekstury ustawiany przez moda" },
        { "Manager::Awake", "tablice podmieniane po Awake" },
        { "ToolController::Awake", "tablice podmieniane po Awake" },
        { "NetAdjust::", "kara kosztu w wyszukiwaniu trasy, nie limit" },
        { "PathFind::", "bufor kolejki wyszukiwania tras" },
        { "AssetEditorRoadUtils", "edytor assetów" },
        { "ElectricityManager::SimulationStepImpl [32767]", "maksymalny ładunek komórki (short), nie numer węzła" },
        { "WaterManager::SimulationStepImpl [32767]", "maksymalne ciśnienie (short), nie numer węzła" },
        { "RocketLaunchAI::SimulationStep [32767]", "popularność (short), nie numer węzła" },
    };

    private static bool Pominiete(string metoda, out string powod)
    {
        foreach (var d in Dozwolone)
            if (metoda.Contains(d.Key))
            {
                powod = d.Value;
                return true;
            }
        powod = null;
        return false;
    }

    private static void TestPokrycia()
    {
        Console.WriteLine();
        Console.WriteLine("[2] Pokrycie miejsc w Assembly-CSharp");
        var modul = ModuleDefinition.ReadModule(Path.Combine(Managed, "Assembly-CSharp.dll"));
        var reguly = new Dictionary<int, List<Latki.Regula>>();
        foreach (var p in Latki.Reguly) reguly[p.Key.MetadataToken] = p.Value;

        var wymagane = new List<int>();
        if (Siatka.Uchwyty) wymagane.AddRange(new[] { 86016, 118784, 119040 });
        int sprawdzone = 0, niepokryte = 0, pominiete = 0;
        var pominieteOpis = new SortedDictionary<string, int>();
        foreach (var typ in Wszystkie(modul.Types))
            foreach (var m in typ.Methods)
            {
                if (!m.HasBody) continue;
                var ins = m.Body.Instructions;
                var pola = new HashSet<string>();
                bool render = false;
                foreach (var i in ins)
                {
                    if (i.Operand is FieldReference f && Pola.Contains(f.Name) && (f.DeclaringType.Name.EndsWith("Manager"))) pola.Add(f.DeclaringType.Name + "." + f.Name);
                    if (i.Operand is MethodReference mr && mr.DeclaringType.Name == "RenderManager" && Render.Contains(mr.Name)) render = true;
                }
                string nazwa = typ.FullName + "::" + m.Name;
                reguly.TryGetValue(m.MetadataToken.ToInt32(), out var r);
                for (int k = 0; k < ins.Count; k++)
                {
                    if (ins[k].OpCode.Code != Code.Ldc_I4) continue;
                    int w = (int)ins[k].Operand;
                    var next = k + 1 < ins.Count ? ins[k + 1].OpCode.Code : Code.Nop;
                    var prev = k > 0 ? ins[k - 1].OpCode.Code : Code.Nop;
                    bool porownanie = Porownanie(next);
                    bool straznik = porownanie && prev.ToString().StartsWith("Stloc");
                    string powodWymogu = null;
                    if (wymagane.Contains(w)) powodWymogu = "uchwyt RenderManagera";
                    else if (w == 49152 && render && !straznik && Siatka.Uchwyty) powodWymogu = "uchwyt odcinka";
                    else if (w == 49152 && porownanie && !straznik && (Siatka.Budynki && pola.Contains("BuildingManager.m_buildings") || Siatka.Bloki && pola.Contains("ZoneManager.m_blocks"))) powodWymogu = "pętla po budynkach/blokach";
                    else if (w == 36864 && porownanie && !straznik && Siatka.Odcinki && pola.Contains("NetManager.m_segments")) powodWymogu = "pętla po odcinkach";
                    else if (w == 32768 && porownanie && !straznik && Siatka.Wezly && pola.Contains("NetManager.m_nodes")) powodWymogu = "pętla po węzłach";
                    else if ((w == 49151 && Siatka.Budynki || w == 36863 && Siatka.Odcinki || w == 32767 && Siatka.Wezly) && pola.Count > 0) powodWymogu = "ostatni numer";
                    else if (w == 32768 && next == Code.Mul && Siatka.Wezly && pola.Contains("NetManager.m_nodes")) powodWymogu = "porcje węzłów na klatkę";
                    else if (w == 1048576 && porownanie && !straznik && pola.Contains("CitizenManager.m_citizens")) powodWymogu = "pętla po mieszkańcach";
                    else if (w == 1048575 && pola.Contains("CitizenManager.m_citizens")) powodWymogu = "ostatni numer mieszkańca";
                    else if (w == 262144 && porownanie && !straznik && typ.Name == "PathFind") powodWymogu = "pętla po pasach w wyszukiwaniu tras";
                    else if ((w == 256 || w == 128) && next == Code.Mul && nazwa == "CitizenManager::SimulationStepImpl") powodWymogu = "porcje mieszkańców/jednostek";
                    if (powodWymogu == null) continue;
                    sprawdzone++;
                    bool pokryte = r != null && r.Any(x => x.Skad == w);
                    if (pokryte) continue;
                    if (Pominiete(nazwa + " [" + w + "]", out string powod))
                    {
                        pominiete++;
                        string klucz = nazwa + " [" + w + "] – " + powod;
                        pominieteOpis[klucz] = pominieteOpis.TryGetValue(klucz, out int n) ? n + 1 : 1;
                        continue;
                    }
                    niepokryte++;
                    Blad("Niepokryte: " + w + " (" + powodWymogu + ") w " + nazwa + " | " + prev + " → " + next);
                }
            }
        Console.WriteLine("  sprawdzonych miejsc: " + sprawdzone + ", niepokrytych: " + niepokryte + ", świadomie pominiętych: " + pominiete);
        foreach (var p in pominieteOpis) Console.WriteLine("    pominięte: " + p.Key + (p.Value > 1 ? " ×" + p.Value : ""));
    }

    private static bool Porownanie(Code c)
    {
        string s = c.ToString();
        return (s.StartsWith("B") && c != Code.Box && c != Code.Br && c != Code.Br_S && c != Code.Brtrue && c != Code.Brtrue_S
                && c != Code.Brfalse && c != Code.Brfalse_S && c != Code.Break)
               || c == Code.Clt || c == Code.Clt_Un || c == Code.Cgt || c == Code.Cgt_Un || c == Code.Ceq;
    }

    private static IEnumerable<TypeDefinition> Wszystkie(IEnumerable<TypeDefinition> typy)
    {
        foreach (var t in typy)
        {
            yield return t;
            foreach (var z in Wszystkie(t.NestedTypes)) yield return z;
        }
    }

    // ---------- 3. Tablice ----------
    private static void TestIndeksowTmpe()
    {
        foreach (var rodzaj in new[] { typeof(ushort), typeof(int), typeof(uint) })
        {
            var ctor = typeof(IndeksTestowy).GetConstructor(new[] { rodzaj });
            var tablica = new IndeksTestowy[65538];
            tablica[0] = new IndeksTestowy(123);
            if (!ZgodnoscTmpe.WypelnijIndeksy(tablica, 2, ctor)) Blad("Brak szybkiej inicjalizacji " + rodzaj);
            if (tablica[0].Id != 123 || tablica[1].Id != 0) Blad("Nadpisano stare elementy " + rodzaj);
            for (int i = 2; i < tablica.Length; i++)
                if (tablica[i].Id != (rodzaj == typeof(ushort) ? unchecked((ushort)i) : i))
                {
                    Blad("Zły indeks " + i + " dla " + rodzaj);
                    break;
                }
        }
        var inny = typeof(IndeksTestowy).GetConstructor(new[] { typeof(long) });
        if (ZgodnoscTmpe.WypelnijIndeksy(new IndeksTestowy[1], 0, inny)) Blad("Nieobsługiwany typ indeksu");
    }

    private static void TestTablic()
    {
        Console.WriteLine();
        Console.WriteLine("[3] Powiększanie Array16 i rezerwacja 65 535");
        var stara = new Array16<int>(49152u);
        stara.ClearUnused();
        var zajete = new HashSet<int> { 1, 2, 3, 100, 4096, 30000, 49151 };
        for (uint i = 49151; i >= 1; i--)
            if (zajete.Contains((int)i)) stara.m_buffer[i] = 7;
            else stara.ReleaseItem((ushort)i);
        var nowa = Tablice.Powieksz(stara, Siatka.Maks, x => x != 0);
        Tablice.Zarezerwuj(nowa, Siatka.Zapas);
        if (nowa.m_size != 65536 || nowa.m_buffer.Length != 65536) Blad("Rozmiar po powiększeniu: " + nowa.m_size);
        foreach (int z in zajete) if (nowa.m_buffer[z] != 7) Blad("Zgubiony obiekt " + z);
        var wydane = new HashSet<int>();
        int pierwszy = -1;
        while (nowa.CreateItem(out ushort id))
        {
            if (pierwszy < 0) pierwszy = id;
            if (id == 0 || id == 65535 || zajete.Contains(id) || !wydane.Add(id)) Blad("Błędny numer z puli: " + id);
            if (wydane.Count > 70000) break;
        }
        int oczekiwane = 65536 - 1 - 1 - zajete.Count;
        if (wydane.Count != oczekiwane) Blad("Wolnych numerów " + wydane.Count + ", oczekiwano " + oczekiwane);
        if (pierwszy != 4) Blad("Pierwszy wydany numer " + pierwszy + " (oczekiwano najniższego wolnego: 4)");
        // Ponowne powiększenie już powiększonej tablicy nic nie zmienia.
        if (!ReferenceEquals(Tablice.Powieksz(nowa, Siatka.Maks, x => x != 0), nowa)) Blad("Powtórne powiększenie utworzyło nową tablicę");
        var maski = Tablice.Powieksz(new ulong[768], Siatka.Maski);
        if (maski.Length != 1024) Blad("Maska bitowa: " + maski.Length);
        var grupy = Tablice.Powieksz(new ushort[] { 5, 6 }, 4, ushort.MaxValue);
        if (grupy[0] != 5 || grupy[1] != 6 || grupy[2] != ushort.MaxValue || grupy[3] != ushort.MaxValue) Blad("Wypełnianie tablicy ushort");
        Console.WriteLine("  wydano " + wydane.Count + " wolnych numerów, zajęte zachowane, 65 535 zarezerwowany");
    }

    // ---------- 4. Uchwyty ----------
    private static void TestUchwytow()
    {
        Console.WriteLine();
        Console.WriteLine("[4] Układ uchwytów RenderManagera");
        int szer = FixedMath.GEqualPowerOf2(FixedMath.Sqrt(Siatka.LiczbaUchwytow));
        int wys = FixedMath.GEqualPowerOf2(Siatka.LiczbaUchwytow / szer);
        Console.WriteLine("  tekstura " + szer + "×" + wys + " = " + szer * wys + " pikseli, uchwytów " + Siatka.LiczbaUchwytow);
        if (szer * wys < Siatka.LiczbaUchwytow) Blad("Tekstura za mała na wszystkie uchwyty");
        if (Siatka.UchwytOdcinki < Siatka.Maks) Blad("Budynki nachodzą na odcinki");
        if (Siatka.UchwytWezly < Siatka.UchwytOdcinki + Siatka.Maks) Blad("Odcinki nachodzą na węzły");
        if (Siatka.UchwytTrasy < Siatka.UchwytWezly + Siatka.Maks) Blad("Węzły nachodzą na trasy");
        // Najwyższy uchwyt: węzeł 65 535 i specjalny kolor wyścigu.
        if (Siatka.UchwytWezly + 65535 >= Siatka.LiczbaUchwytow || Siatka.UchwytTrasy + 256 >= Siatka.LiczbaUchwytow) Blad("Uchwyt poza tablicą");
    }
}

// Publiczny typ z innego zestawu, tak jak struktury rozszerzeń TM:PE.
public struct IndeksTestowy
{
    public readonly long Id;
    public IndeksTestowy(ushort id) { Id = id; }
    public IndeksTestowy(int id) { Id = id; }
    public IndeksTestowy(uint id) { Id = id; }
    public IndeksTestowy(long id) { Id = id; }
}
