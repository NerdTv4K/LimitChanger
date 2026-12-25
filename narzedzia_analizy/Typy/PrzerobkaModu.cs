using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

// Przeróbka DLL moda pod grę z poszerzonym numerem postaci:
// ziarna = poszerzone miejsca gry (klucze z sygnatur sprzed przeróbki), dalej ta sama analiza i przerabiacz.
public static class PrzerobkaModu
{
    public sealed class Wynik
    {
        public byte[] Bajty;          // null = mod bez zmian
        public readonly List<string> Raport = new List<string>();
        public readonly List<string> Bledy = new List<string>();
    }

    // Foldery z innymi modami – zależności (CitiesHarmony.Harmony, UnifiedUILib…) bywają w cudzych folderach.
    public static readonly List<string> FolderyModow = new List<string>();
    // Konfiguracja: analiza (ziarna/korzenie), nazwy parametrów numerów w łatkach Harmony, typy struktur w łatkach.
    public static Func<AnalizaId> NowaAnaliza = Postacie.NowaAnaliza;
    public static AnalizaId OstatniaAnaliza; // do diagnostyki
    public static HashSet<string> NazwyLatek = Postacie.NazwyParametrow;
    public static HashSet<string> TypyLatek = new HashSet<string> { "CitizenInstance" };
    public static HashSet<string> NazwyZwrotowLatek = new HashSet<string>();
    private static Dictionary<string, string> indeks;

    private sealed class Resolver : DefaultAssemblyResolver
    {
        // Zależności czytamy z BAJTÓW (plik od razu zamknięty). Czytanie po ścieżce trzymało pliki otwarte i późniejszy zapis
        // przerobionych DLL (TMPE.API, UnifiedUILib…) kończył się „Sharing violation”.
        private readonly Dictionary<string, AssemblyDefinition> wczytane = new Dictionary<string, AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);

        public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            if (wczytane.TryGetValue(name.Name, out var juz)) return juz;
            string plik = null;
            foreach (var d in GetSearchDirectories())
                foreach (var roz in new[] { ".dll", ".exe" })
                {
                    var p = Path.Combine(d, name.Name + roz);
                    if (plik == null && File.Exists(p)) plik = p;
                }
            if (plik == null)
            {
                if (indeks == null)
                {
                    indeks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var f in FolderyModow)
                        if (Directory.Exists(f))
                            foreach (var d in Directory.GetFiles(f, "*.dll", SearchOption.AllDirectories))
                                if (!indeks.ContainsKey(Path.GetFileNameWithoutExtension(d))) indeks[Path.GetFileNameWithoutExtension(d)] = d;
                }
                indeks.TryGetValue(name.Name, out plik);
            }
            if (plik == null) return base.Resolve(name, parameters); // np. mscorlib z GAC (pliki systemowe – nie zapisujemy ich)
            var a = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(plik)), new ReaderParameters { AssemblyResolver = this, ReadingMode = ReadingMode.Immediate });
            wczytane[name.Name] = a;
            return a;
        }
    }

    // Jeden DLL (do testów); w grze używamy PrzerobFolder – DLL-e jednego moda analizowane wspólnie.
    public static Wynik Przerob(byte[] dll, string folderModa, string folderGry, HashSet<string> kluczeGry, HashSet<string> podwojneGry)
    {
        var wyniki = PrzerobWiele(new[] { new KeyValuePair<string, byte[]>("mod.dll", dll) }, folderModa, folderGry, kluczeGry, podwojneGry);
        return wyniki["mod.dll"];
    }

    // Cały folder moda naraz: interfejsy w jednym DLL, implementacje w drugim (np. TMPE.API + TrafficManager) dostają spójne typy.
    public static Dictionary<string, Wynik> PrzerobWiele(IEnumerable<KeyValuePair<string, byte[]>> pliki, string folderModa, string folderGry,
        HashSet<string> kluczeGry, HashSet<string> podwojneGry)
    {
        var wyniki = new Dictionary<string, Wynik>();
        FolderGry = folderGry;
        var resolver = new Resolver();
        resolver.AddSearchDirectory(folderGry);
        if (folderModa != null) resolver.AddSearchDirectory(folderModa);
        var moduly = new List<KeyValuePair<string, ModuleDefinition>>();
        var bezGry = new List<KeyValuePair<string, ModuleDefinition>>();
        foreach (var p in pliki)
        {
            wyniki[p.Key] = new Wynik();
            try
            {
                // Strumień zostaje otwarty; tryb Immediate wczytuje wszystko od razu.
                var mod = ModuleDefinition.ReadModule(new MemoryStream(p.Value), new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate });
                // Mod bez odwołań do Assembly-CSharp i ICities nie wymaga przeróbki.
                if (mod.AssemblyReferences.Any(r => r.Name == "Assembly-CSharp" || r.Name == "ICities")) moduly.Add(new KeyValuePair<string, ModuleDefinition>(p.Key, mod));
                else bezGry.Add(new KeyValuePair<string, ModuleDefinition>(p.Key, mod));
            }
            catch (Exception e) { wyniki[p.Key].Bledy.Add("Odczyt: " + e.Message); }
        }
        // 13.12 (Discord, war4sure; Commuter Destination 2475986859): DLL tego samego moda BEZ odwołań do gry, z którego
        // korzysta przerabiany DLL (CommuterDestination.Core z interfejsem IGameBridge(ushort …)), też musi wejść do
        // przeróbki – inaczej implementacja w CS1 dostaje uint, interfejs zostaje z ushort i Mono odrzuca klasę
        // („TypeLoadException: Could not load type Bridge”), a mod nie ma instancji (UnifiedUI wywracał się na tym przy
        // tworzeniu przycisków Pickera i innych modów).
        for (bool dodano = moduly.Count > 0; dodano;)
        {
            dodano = false;
            var uzywane = new HashSet<string>(moduly.SelectMany(m => m.Value.AssemblyReferences.Select(r => r.Name)));
            // Tylko biblioteki samego moda (wspólny przedrostek nazwy: CommuterDestination.Core ↔ CommuterDestination.CS1),
            // nie dołączone cudze (Newtonsoft, Harmony…), których sygnatur nie wolno zmieniać.
            var przedrostki = new HashSet<string>(moduly.Where(m => m.Value.Assembly != null).Select(m => m.Value.Assembly.Name.Name.Split('.')[0]));
            foreach (var b in bezGry.ToList())
                if (b.Value.Assembly != null && uzywane.Contains(b.Value.Assembly.Name.Name) && przedrostki.Contains(b.Value.Assembly.Name.Name.Split('.')[0]))
                {
                    moduly.Add(b); bezGry.Remove(b); dodano = true;
                }
        }
        if (moduly.Count == 0) return wyniki;

        var a = NowaAnaliza();
        foreach (var k in kluczeGry) a.Polacz(k, AnalizaId.Korzen);
        a.PodwojneUzyte.UnionWith(podwojneGry);
        foreach (var kv in moduly) ZiarnaLatek(a, kv.Value);
        foreach (var kv in moduly) NumberedParameters(a, kv.Value, true);
        // Składowe gry (Assembly-CSharp, ICities…) z ushort, których gra NIE poszerzyła (np. PropManager.CreateProp – numer
        // propa): osobny korzeń, żeby mod łączący różne numery w jednej zmiennej nie zmienił ich sygnatur.
        a.Korzenie.Add("OBCE");
        foreach (var kv in moduly) ObceNieId(a, kv.Value, kluczeGry);
        OstatniaAnaliza = a;
        if (moduly.Any(x => FixedTables.Worth(x.Value))) a.Pushed = new Dictionary<Mono.Cecil.Cil.Instruction, HashSet<string>>();
        for (int przebieg = 0; przebieg < 2; przebieg++)
        {
            foreach (var kv in moduly) a.Analizuj(kv.Value);
            if (przebieg == 0) foreach (var kv in moduly) { int n = NumberedParameters(a, kv.Value, false); if (n > 0) wyniki[kv.Key].Raport.Add("Harmony parameters given by number (__0...) 16 -> 32 bits: " + n); }
        }

        // Tables "object number = index" with a size written into the mod. Decided on the original code, changed at the end.
        var fixedTables = new FixedTables(a, moduly.Select(x => x.Value));
        try { if (a.Pushed != null) fixedTables.Find(); }
        catch (Exception e) { fixedTables = null; wyniki[moduly[0].Key].Bledy.Add("Fixed-size tables not checked: " + e.Message); }

        var zmienione = new HashSet<ModuleDefinition>();
        foreach (var kv in moduly)
        {
            var w = wyniki[kv.Key];
            try
            {
                var prz = new PrzerabiaczId(kv.Value, a);
                prz.Wykonaj();
                w.Raport.AddRange(prz.Raport);
                w.Bledy.AddRange(prz.Bledy);
                int refl = Refleksja.Popraw(kv.Value, a, w.Raport);
                int kody = ZamienOpKody(kv.Value);
                if (kody > 0) w.Raport.Add("Transpilery: kody 16-bit → 32-bit: " + kody);
                int stale = StaleZnanychModow(kv.Value, w.Raport);
                int rzut = PoprawRzutowaniaKolekcji(kv.Value);
                if (rzut > 0) w.Raport.Add("Rzutowania kolekcji <ushort> → <uint>: " + rzut);
                int odp = RozpakowanieRefleksji(kv.Value);
                if (odp > 0) w.Raport.Add("Odczyt pól przez refleksję (unbox ushort → Convert): " + odp);
                int fixedSizes = fixedTables == null ? 0 : fixedTables.Apply(kv.Value, w.Raport);
                if (prz.Zmian + refl + kody + stale + rzut + odp + fixedSizes > 0) zmienione.Add(kv.Value);
            }
            catch (Exception e) { w.Bledy.Add("Przeróbka: " + e.Message); w.Bajty = null; }
        }
        // Interfejsy z innego DLL tego samego moda (np. TMPE.API ↔ TrafficManager): implementacja ma uint, interfejs ushort
        // → poszerzamy interfejs i wszystkie odwołania do niego (inaczej Mono odrzuca klasy: „metoda nie ma implementacji”).
        try
        {
            int ile = WyrownajInterfejsy(moduly.Select(x => x.Value).ToList(), zmienione);
            if (ile > 0) foreach (var kv in moduly) if (zmienione.Contains(kv.Value)) wyniki[kv.Key].Raport.Add("Wyrównane interfejsy między DLL: " + ile);
        }
        catch (Exception e) { foreach (var kv in moduly) wyniki[kv.Key].Bledy.Add("Wyrównanie interfejsów: " + e.Message); }
        foreach (var kv in moduly)
        {
            var w = wyniki[kv.Key];
            if (!zmienione.Contains(kv.Value)) continue;
            try
            {
                using (var ms = new MemoryStream())
                {
                    kv.Value.Write(ms);
                    w.Bajty = ms.ToArray();
                }
            }
            catch (Exception e) { w.Bledy.Add("Zapis: " + e.Message); w.Bajty = null; }
        }
        return wyniki;
    }

    // Transpilery Harmony w modach szukają w kodzie gry wzorców z 16-bitowymi instrukcjami (np. ldarg.s; stind.i2 przy zapisie
    // numeru węzła do parametru out). Po poszerzeniu gra ma tam wersje 32-bitowe – zamieniamy odwołania do pól OpCodes.
    private static readonly Dictionary<string, string> KodyWzorcow = new Dictionary<string, string>
    { { "Stind_I2", "Stind_I4" }, { "Ldind_U2", "Ldind_U4" }, { "Ldelem_U2", "Ldelem_U4" }, { "Stelem_I2", "Stelem_I4" } };

    private static int ZamienOpKody(ModuleDefinition mod)
    {
        if (!mod.AssemblyReferences.Any(r => r.Name.Contains("Harmony"))) return 0;
        int ile = 0;
        foreach (var m in AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(x => x.HasBody))
            foreach (var i in m.Body.Instructions)
                if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldsfld && i.Operand is FieldReference f && f.DeclaringType.FullName == "System.Reflection.Emit.OpCodes" &&
                    KodyWzorcow.TryGetValue(f.Name, out var nowa))
                {
                    i.Operand = new FieldReference(nowa, f.FieldType, f.DeclaringType);
                    ile++;
                }
        return ile;
    }

    // castclass/isinst X<ushort>, którego wynik trafia prosto do miejsca typu X<uint> (zwrot, zmienna, pole) – np. TM:PE
    // (FastList<ushort>)pole.GetValue(…) na poszerzonym polu gry FastList<uint>. Tylko przy dokładnym dopasowaniu typów.
    public static int PoprawRzutowaniaKolekcji(ModuleDefinition mod)
    {
        int ile = 0;
        foreach (var m in AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(x => x.HasBody))
            foreach (var i in m.Body.Instructions)
            {
                if ((i.OpCode.Code != Mono.Cecil.Cil.Code.Castclass && i.OpCode.Code != Mono.Cecil.Cil.Code.Isinst) || !(i.Operand is GenericInstanceType g)) continue;
                if (!g.GenericArguments.Any(x => x.MetadataType == MetadataType.UInt16)) continue;
                var n = i.Next;
                TypeReference cel = null;
                if (n == null) continue;
                switch (n.OpCode.Code)
                {
                    case Mono.Cecil.Cil.Code.Ret: cel = m.ReturnType; break;
                    case Mono.Cecil.Cil.Code.Stfld: case Mono.Cecil.Cil.Code.Stsfld: cel = (n.Operand as FieldReference)?.FieldType; break;
                    case Mono.Cecil.Cil.Code.Stloc: case Mono.Cecil.Cil.Code.Stloc_S: cel = (n.Operand as Mono.Cecil.Cil.VariableDefinition)?.VariableType; break;
                    case Mono.Cecil.Cil.Code.Stloc_0: cel = m.Body.Variables.Count > 0 ? m.Body.Variables[0].VariableType : null; break;
                    case Mono.Cecil.Cil.Code.Stloc_1: cel = m.Body.Variables.Count > 1 ? m.Body.Variables[1].VariableType : null; break;
                    case Mono.Cecil.Cil.Code.Stloc_2: cel = m.Body.Variables.Count > 2 ? m.Body.Variables[2].VariableType : null; break;
                    case Mono.Cecil.Cil.Code.Stloc_3: cel = m.Body.Variables.Count > 3 ? m.Body.Variables[3].VariableType : null; break;
                }
                if (cel == null) continue;
                if (cel.FullName == g.FullName.Replace("System.UInt16", "System.UInt32") && cel.FullName != g.FullName)
                {
                    i.Operand = cel;
                    ile++;
                }
            }
        return ile;
    }

    // ---------- Rozmiary gry wpisane na sztywno w znanych modach ----------
    // Kompilator wkleja stałe gry (NetManager.MAX_SEGMENT_COUNT = 36864 itd.) jako liczby. Traffic Manager (TM:PE) ma
    // tablice i pętle o rozmiarze gry – przy limicie 262 144 muszą być tak samo duże jak tablice gry.
    public const int LimitObiektow = 262144;
    public const int LimitPasow = 1048576; // pasy i jednostki ścieżek (DuzeLimity w modzie)

    private static readonly Dictionary<int, int> StaleTmpe = new Dictionary<int, int>
    {
        { 36864, LimitObiektow },      // odcinki
        { 73728, 2 * LimitObiektow },  // końce odcinków (2 na odcinek)
        { 49152, LimitObiektow },      // budynki
        { 32768, LimitObiektow },      // węzły
        { 16384, LimitObiektow },      // pojazdy (ogranicznik listy)
    };

    // Typy, w których 32768/16384 to wartości wyliczenia ExtVehicleType, a nie rozmiary; w CustomPathFind 32768 to
    // ogranicznik listy pasów w węźle (nie liczba węzłów).
    private static readonly HashSet<string> BezWezlowTmpe = new HashSet<string> { "ExtVehicleManager", "VehicleRestrictionsManager", "CustomPathFind" };

    // Improved Public Transport 2: własne tablice na pojazdy (16384 w OnLevelLoaded → Init) i węzły (32768), plus
    // ograniczniki pętli po węzłach (32768) i pasach (262144). Te same liczby z And to flagi – zostają.
    private static int StaleIpt2(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4) continue;
                    var nast = i.Next?.OpCode.Code;
                    bool rozmiarLubPetla = nast == Mono.Cecil.Cil.Code.Newarr || nast == Mono.Cecil.Cil.Code.Blt || nast == Mono.Cecil.Cil.Code.Blt_S
                        || nast == Mono.Cecil.Cil.Code.Ble || nast == Mono.Cecil.Cil.Code.Ble_S || nast == Mono.Cecil.Cil.Code.Bge || nast == Mono.Cecil.Cil.Code.Bge_S
                        || nast == Mono.Cecil.Cil.Code.Bgt || nast == Mono.Cecil.Cil.Code.Bgt_S;
                    int v = (int)i.Operand;
                    if (v == 16384 && m.Name == "OnLevelLoaded" && nast != Mono.Cecil.Cil.Code.And) { i.Operand = LimitObiektow; ile++; }
                    else if (v == 32768 && rozmiarLubPetla) { i.Operand = LimitObiektow; ile++; }
                    else if (v == 262144 && rozmiarLubPetla) { i.Operand = LimitPasow; ile++; }
                }
        if (ile > 0) raport.Add("IPT2: poszerzone stałe rozmiarów: " + ile);
        return ile;
    }

    // ---------- Skrypty wczytywane w trakcie gry (Adaptive Roads: skrypty dróg w assetach) ----------
    // AR ładuje skompilowane skrypty z assetów przez Assembly.Load(bajty) (ScriptCompiler.AddAssembly). Skrypt był
    // budowany na nieprzerobionym AR: woła np. KianCommons.NetUtil.GetHeadNode(ushort) : ushort i czyta pola
    // PredicateBase.SegmentID/NodeID (ushort). Po przeróbce AR ma tam uint → „MissingMethodException: GetHeadNode”
    // przy każdym warunku (zgłoszenie GitHub #2: ~12 000 błędów przy wczytaniu). Odwołania skryptu do zestawu `cel`,
    // których sygnatura ushort już nie istnieje, przestawiamy na wersję uint (na stosie oba są int32, więc kod skryptu
    // działa bez zmian). Wołane z moda LC przez refleksję. Zwraca null, gdy nic nie trzeba zmieniać.
    // 11.12 (GitHub #7, Adaptive Networks Remain 4.0.6.10): samo przestawienie sygnatur nie wystarczało – skrypty czytają też
    // pola gry (NetLane.m_segment → „MissingFieldException”) i tablice AR (NetNodeExt.SegmentIDs: ushort[] → uint[]), a po
    // zmianie typu trzeba też poszerzyć zmienne i dostęp do elementów. Dlatego skrypt idzie przez pełną przeróbkę modów
    // (ta sama analiza co DLL modów), z kluczami gry i kluczami składowych AR, które przeróbka AR poszerzyła.
    // Ustawiane przez łatkę przy przeróbce gry; null = tylko stary, prosty tryb niżej.
    public static HashSet<string> KluczeSkryptow, PodwojneSkryptow;
    public static string FolderGrySkryptow;

    public static byte[] PrzerobSkrypt(byte[] dane, System.Reflection.Assembly cel, List<string> raport)
    {
        if (KluczeSkryptow != null && FolderGrySkryptow != null)
        {
            try
            {
                var pelny = PrzerobSkryptPelny(dane, cel, raport);
                if (pelny != null) return pelny;
            }
            catch (Exception e) { raport.Add("pełna przeróbka: " + e.Message); }
        }
        return PrzerobSkryptProsty(dane, cel, raport);
    }

    private static byte[] PrzerobSkryptPelny(byte[] dane, System.Reflection.Assembly cel, List<string> raport)
    {
        var mod = ModuleDefinition.ReadModule(new MemoryStream(dane), new ReaderParameters { ReadingMode = ReadingMode.Immediate });
        string nazwaCelu = cel.GetName().Name;
        const System.Reflection.BindingFlags wsz = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
        Func<string, string> szer = s => s.Replace("System.UInt16", "System.UInt32");
        // Klucz miejsca, gdy typ zmienił się z ushort na uint (wprost albo jako element tablicy).
        Func<string, string, string, string> klucz = (stary, nowy, k) =>
            stary == nowy || szer(stary) != nowy ? null :
            stary.TrimEnd('&') == "System.UInt16" ? k :
            stary.TrimEnd('&') == "System.UInt16[]" ? "E:" + k : null;
        var dodatkowe = new HashSet<string>();
        var zrobione = new HashSet<string>();
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.Operand is FieldReference fr && !(fr is FieldDefinition))
                    {
                        if (!(fr.DeclaringType.Scope is AssemblyNameReference an) || an.Name != nazwaCelu || !zrobione.Add("F" + fr.FullName)) continue;
                        var f = cel.GetType(fr.DeclaringType.FullName.Replace('/', '+'), false)?.GetField(fr.Name, wsz);
                        var k = f == null ? null : klucz(fr.FieldType.FullName, f.FieldType.FullName, AnalizaId.Pole(fr));
                        if (k != null) dodatkowe.Add(k);
                    }
                    else if (i.Operand is MethodReference mr && !(mr is MethodDefinition) && !(mr is GenericInstanceMethod))
                    {
                        if (!(mr.DeclaringType.Scope is AssemblyNameReference an) || an.Name != nazwaCelu || !zrobione.Add("M" + mr.FullName)) continue;
                        var ty = cel.GetType(mr.DeclaringType.FullName.Replace('/', '+'), false);
                        if (ty == null) continue;
                        string[] stare = mr.Parameters.Select(p => p.ParameterType.FullName).ToArray();
                        System.Reflection.MethodBase[] kand = mr.Name == ".ctor" ? (System.Reflection.MethodBase[])ty.GetConstructors(wsz) : ty.GetMethods(wsz).Where(x => x.Name == mr.Name).ToArray();
                        Func<System.Reflection.MethodBase, string[]> par = x => x.GetParameters().Select(p => p.ParameterType.FullName ?? "").ToArray();
                        Func<System.Reflection.MethodBase, string> zw = x => (x as System.Reflection.MethodInfo)?.ReturnType.FullName ?? "System.Void";
                        if (kand.Any(x => par(x).SequenceEqual(stare) && zw(x) == mr.ReturnType.FullName)) continue; // bez zmian
                        var nowy = kand.FirstOrDefault(x => par(x).SequenceEqual(stare.Select(szer)) && zw(x) == szer(mr.ReturnType.FullName));
                        if (nowy == null) continue;
                        var np = par(nowy);
                        for (int k = 0; k < stare.Length; k++)
                        {
                            var kl = klucz(stare[k], np[k], AnalizaId.Param(mr, k));
                            if (kl != null) dodatkowe.Add(kl);
                        }
                        var kr = klucz(mr.ReturnType.FullName, zw(nowy), AnalizaId.Zwrot(mr));
                        if (kr != null) dodatkowe.Add(kr);
                    }
                }
        var klucze = new HashSet<string>(KluczeSkryptow);
        klucze.UnionWith(dodatkowe);
        var wyniki = PrzerobWiele(new[] { new KeyValuePair<string, byte[]>("skrypt.dll", dane) }, null, FolderGrySkryptow, klucze, PodwojneSkryptow ?? new HashSet<string>());
        var w = wyniki["skrypt.dll"];
        if (w.Bajty == null) return null;
        raport.Add("pełna przeróbka, miejsca AR: " + dodatkowe.Count);
        foreach (var b in w.Bledy.Take(3)) raport.Add("! " + b);
        return w.Bajty;
    }

    private static byte[] PrzerobSkryptProsty(byte[] dane, System.Reflection.Assembly cel, List<string> raport)
    {
        var mod = ModuleDefinition.ReadModule(new MemoryStream(dane), new ReaderParameters { ReadingMode = ReadingMode.Immediate });
        string nazwaCelu = cel.GetName().Name;
        const System.Reflection.BindingFlags wsz = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
        var u32 = mod.TypeSystem.UInt32;
        var zrobione = new HashSet<MemberReference>();
        int pola = 0, metody = 0;
        Func<TypeReference, Type> typCelu = t =>
        {
            if (!(t.Scope is AssemblyNameReference an) || an.Name != nazwaCelu) return null;
            return cel.GetType(t.FullName.Replace('/', '+'), false);
        };
        Func<string, string> szer = s => s.Replace("System.UInt16", "System.UInt32");
        Func<TypeReference, TypeReference> naU32 = t =>
            t.MetadataType == MetadataType.UInt16 ? u32 :
            t is ByReferenceType br && br.ElementType.MetadataType == MetadataType.UInt16 ? (TypeReference)new ByReferenceType(u32) : t;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.Operand is FieldReference fr && !(fr is FieldDefinition) && zrobione.Add(fr))
                    {
                        var ty = typCelu(fr.DeclaringType);
                        var f = ty?.GetField(fr.Name, wsz);
                        if (f != null && f.FieldType == typeof(uint) && fr.FieldType.MetadataType == MetadataType.UInt16) { fr.FieldType = u32; pola++; }
                    }
                    else if (i.Operand is MethodReference mr && !(mr is MethodDefinition) && !(mr is GenericInstanceMethod) && zrobione.Add(mr))
                    {
                        var ty = typCelu(mr.DeclaringType);
                        if (ty == null) continue;
                        string[] stare = mr.Parameters.Select(p => p.ParameterType.FullName).ToArray();
                        System.Reflection.MethodBase[] kandydaci = mr.Name == ".ctor" ? (System.Reflection.MethodBase[])ty.GetConstructors(wsz) : ty.GetMethods(wsz).Where(x => x.Name == mr.Name).ToArray();
                        Func<System.Reflection.MethodBase, string[]> par = x => x.GetParameters().Select(p => p.ParameterType.FullName ?? "").ToArray();
                        Func<System.Reflection.MethodBase, string> zw = x => (x as System.Reflection.MethodInfo)?.ReturnType.FullName ?? "System.Void";
                        if (kandydaci.Any(x => par(x).SequenceEqual(stare) && zw(x) == mr.ReturnType.FullName)) continue; // istnieje bez zmian
                        var nowy = kandydaci.FirstOrDefault(x => par(x).SequenceEqual(stare.Select(szer)) && zw(x) == szer(mr.ReturnType.FullName));
                        if (nowy == null) continue;
                        foreach (var p in mr.Parameters) p.ParameterType = naU32(p.ParameterType);
                        mr.ReturnType = naU32(mr.ReturnType);
                        metody++;
                    }
                }
        if (pola + metody == 0) return null;
        raport.Add("pola " + pola + ", metody " + metody);
        using (var ms = new MemoryStream()) { mod.Write(ms); return ms.ToArray(); }
    }

    // PropControl (Workshop 2956854293): skala propów w tablicy float[65536] (PropInstancePatches.ScalingData, numer propa = indeks).
    // W pełnym trybie propy mają numery do 262 144 → postawienie propa > 65 535 rzucało „Array index is out of range”
    // w CreatePropPostfix, a potem w RenderInstance co klatkę (zgłoszenie GitHub #4). Poszerzamy tablicę i jej pętlę
    // (65536 → limit propów), a odczyt zapisu (ScalingSerializer.Data.Deserialize) przyjmuje też krótszą tablicę
    // ze starych zapisów: „długość != Length → przerwij” zamieniamy na „długość > Length → przerwij”, pętla czyta tyle wpisów,
    // ile jest w zapisie (reszta zostaje 1 = skala domyślna).
    private static int StalePropControl(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0, odczyt = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                var ins = m.Body.Instructions;
                if (m.IsConstructor && m.IsStatic && t.Name == "PropInstancePatches")
                    foreach (var i in ins)
                        if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 && i.Operand is int v && v == 65536 &&
                            (i.Next?.OpCode.Code == Mono.Cecil.Cil.Code.Newarr || Porownanie(i.Next.OpCode.Code)))
                        { i.Operand = LimitObiektow; ile++; }
                if (m.Name != "Deserialize" || !ins.Any(x => x.Operand is MethodReference r && r.Name == "get_ScalingArray")) continue;
                // ldloc dl; call get_ScalingArray; ldlen; conv.i4; beq → ble  (dl <= Length: czytamy dalej)
                Mono.Cecil.Cil.VariableDefinition dl = null;
                for (int k = 0; k + 4 < ins.Count; k++)
                {
                    var a = ins[k]; var c = ins[k + 1];
                    if (!(c.Operand is MethodReference r && r.Name == "get_ScalingArray") || ins[k + 2].OpCode.Code != Mono.Cecil.Cil.Code.Ldlen || ins[k + 3].OpCode.Code != Mono.Cecil.Cil.Code.Conv_I4) continue;
                    var sk = ins[k + 4];
                    var zm = ZmiennaLd(a, m);
                    if (dl == null && zm != null && (sk.OpCode.Code == Mono.Cecil.Cil.Code.Beq || sk.OpCode.Code == Mono.Cecil.Cil.Code.Beq_S))
                    {
                        dl = zm;
                        sk.OpCode = sk.OpCode.Code == Mono.Cecil.Cil.Code.Beq ? Mono.Cecil.Cil.OpCodes.Ble : Mono.Cecil.Cil.OpCodes.Ble_S;
                        odczyt++;
                    }
                    // Wersja Debug (tak jest wydany PropControl): ceq; ldc.i4.0; ceq (= „!=”) → cgt; nop; nop (= „>”).
                    else if (dl == null && zm != null && sk.OpCode.Code == Mono.Cecil.Cil.Code.Ceq && k + 6 < ins.Count &&
                             ins[k + 5].OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4_0 && ins[k + 6].OpCode.Code == Mono.Cecil.Cil.Code.Ceq)
                    {
                        dl = zm;
                        sk.OpCode = Mono.Cecil.Cil.OpCodes.Cgt;
                        ins[k + 5].OpCode = Mono.Cecil.Cil.OpCodes.Nop; ins[k + 5].Operand = null;
                        ins[k + 6].OpCode = Mono.Cecil.Cil.OpCodes.Nop; ins[k + 6].Operand = null;
                        odczyt++;
                    }
                    else if (dl != null && zm != dl && Porownanie(sk.OpCode.Code))
                    {
                        // granica pętli odczytu: Length → dl
                        c.OpCode = Mono.Cecil.Cil.OpCodes.Ldloc; c.Operand = dl;
                        ins[k + 2].OpCode = Mono.Cecil.Cil.OpCodes.Nop; ins[k + 2].Operand = null;
                        ins[k + 3].OpCode = Mono.Cecil.Cil.OpCodes.Nop; ins[k + 3].Operand = null;
                        odczyt++;
                    }
                }
            }
        if (ile + odczyt > 0) raport.Add("PropControl: skala propów 65536 → " + LimitObiektow + ": " + ile + ", odczyt starszych zapisów: " + odczyt);
        return ile + odczyt;
    }

    // Light and Shade (Workshop 3852056941, RealLight): tablice „numer = indeks” na sztywno po 65 536 –
    // ImtFar.SegmentPass/NodePass (numery odcinków/węzłów; łatka NetSegment/NetNode.RenderInstance) i
    // VehicleLights.Effect _seen/_brake/_beam/_clear (numery pojazdów). W pełnym trybie numery sięgają 262 144 →
    // „Array index is out of range”. Zmieniamy tylko „ldc.i4 65536; newarr” w tych dwóch klasach (inne 65536 w modzie to
    // tekstura 256×256, porcje drzew, flagi – zostają). GitHub #7 (wkmyeve).
    private static int StaleLightAndShade(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types).Where(x => x.FullName.StartsWith("RealLight.") && (x.Name == "ImtFar" || x.FullName.Contains("VehicleLights"))))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                    if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 && i.Operand is int v && v == 65536 && i.Next?.OpCode.Code == Mono.Cecil.Cil.Code.Newarr)
                    { i.Operand = LimitObiektow; ile++; }
        if (ile > 0) raport.Add("Light and Shade: tablice numerów 65536 → " + LimitObiektow + ": " + ile);
        return ile;
    }

    // RoadMishaps 1.2.0 (Workshop 3825604568): ~20 tablic danych pojazdów na sztywno po 65 536 (Vehicles.Hazard, PinPos…,
    // PullOver, Swerves), czyszczone Array.Clear(…, 0, 65536) i pętla SaveGuard „i < 65536”. W pełnym trybie pojazdy mają
    // numery do 262 144 → „Array index is out of range” w RenderPrefix/AudioPrefix przy każdym aucie > 65 535 i miganie aut
    // (zgłoszenie Discord 12.12, TheReal-PotentialMan). Wszystkie te 65536 to rozmiar „numer pojazdu = indeks”, więc
    // poszerzamy każde ldc.i4 65536 poza operacjami bitowymi/arytmetyką (65535f w PullOver to ldc.r4 – nie ruszamy).
    private static int StaleRoadMishaps(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4 || !(i.Operand is int v) || v != 65536) continue;
                    var nast = i.Next?.OpCode.Code;
                    if (nast == Mono.Cecil.Cil.Code.And || nast == Mono.Cecil.Cil.Code.Or || nast == Mono.Cecil.Cil.Code.Xor ||
                        nast == Mono.Cecil.Cil.Code.Mul || nast == Mono.Cecil.Cil.Code.Div || nast == Mono.Cecil.Cil.Code.Div_Un ||
                        nast == Mono.Cecil.Cil.Code.Rem || nast == Mono.Cecil.Cil.Code.Rem_Un) continue;
                    i.Operand = LimitObiektow; ile++;
                }
        if (ile > 0) raport.Add("RoadMishaps: tablice pojazdów 65536 → " + LimitObiektow + ": " + ile);
        return ile;
    }

    // Intersection Marking Tool 1.15: transpiler LoadCustomContent ma na sztywno numery zmiennych z gry 1.21.1
    // (GameObject 47, NetInfo 54, bool 55). W 1.21.2 przesunęły się – podstawiamy numery wyliczone z bieżącej gry
    // (ostatni GameObject przed NetInfo, NetInfo, pierwszy bool po NetInfo). Gdy gra ma stare numery – nic nie zmieniamy.
    internal static string FolderGry;
    private static int StaleImt(ModuleDefinition mod, List<string> raport)
    {
        return EnterImt(mod, raport) + LoopsImt(mod, raport) + ZmienneImt(mod, raport);
    }

    // IMT packs the entrance of a point (segment or node number) into the low 16 bits of the point ID:
    // entrance | index << 16 | type << 24. GitHub #10 kept that cut, which was right only for numbers below 65 536.
    // GitHub #17: with a higher number the entrance spilled into the index and was cut when read back, so new markings
    // vanished after loading and could not be pasted. The upper entrance bits now go to the free bits 27-30.
    // Numbers below 65 536 give exactly the same ID as the original mod, so existing saves do not change.
    private static int EnterImt(ModuleDefinition mod, List<string> raport)
    {
        var point = AnalizaId.Wszystkie(mod.Types).FirstOrDefault(x => x.FullName == "IMT.Manager.MarkingPoint");
        if (point == null) return 0;
        MethodDefinition Find(string name, params string[] p) => point.Methods.FirstOrDefault(m => m.IsStatic && m.HasBody && m.Name == name && m.Parameters.Select(x => x.ParameterType.FullName).SequenceEqual(p));
        const string pointType = "IMT.Manager.MarkingPoint/PointType";
        var getId = Find("GetId", "System.UInt32", "System.Byte", pointType);
        var getEnter = Find("GetEnter", "System.Int32");
        var getType = Find("GetType", "System.Int32");
        var fromId = point.Methods.FirstOrDefault(m => m.IsStatic && m.HasBody && m.Name == "FromId" && m.Parameters.Count == 4 && m.Parameters[0].ParameterType.FullName == "System.Int32");
        var contains = fromId?.Parameters[1].ParameterType.Resolve()?.Methods.FirstOrDefault(m => m.Name == "ContainsEnter" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.UInt32");
        if (getId == null || getEnter == null || getEnter.ReturnType.FullName != "System.UInt32" || getType == null || fromId == null || contains == null)
        {
            raport.Add("IMT: MarkingPoint has an unknown layout - point IDs left alone");
            return 0;
        }
        void Body(MethodDefinition m, params Mono.Cecil.Cil.Instruction[] code)
        {
            m.Body.Instructions.Clear(); m.Body.ExceptionHandlers.Clear(); m.Body.Variables.Clear();
            foreach (var i in code) m.Body.Instructions.Add(i);
        }
        Mono.Cecil.Cil.Instruction Op(Mono.Cecil.Cil.OpCode o) => Mono.Cecil.Cil.Instruction.Create(o);
        Mono.Cecil.Cil.Instruction Int(int v) => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4, v);
        var arg0 = Mono.Cecil.Cil.OpCodes.Ldarg_0; var and = Mono.Cecil.Cil.OpCodes.And; var or = Mono.Cecil.Cil.OpCodes.Or;
        var shl = Mono.Cecil.Cil.OpCodes.Shl; var shr = Mono.Cecil.Cil.OpCodes.Shr; var ret = Mono.Cecil.Cil.OpCodes.Ret;
        // (enter & 0xFFFF) | index << 16 | type >> 1 << 24 | enter >> 16 << 27
        Body(getId,
            Op(arg0), Int(65535), Op(and),
            Op(Mono.Cecil.Cil.OpCodes.Ldarg_1), Int(16), Op(shl), Op(or),
            Op(Mono.Cecil.Cil.OpCodes.Ldarg_2), Int(1), Op(shr), Int(24), Op(shl), Op(or),
            Op(arg0), Int(16), Op(Mono.Cecil.Cil.OpCodes.Shr_Un), Int(27), Op(shl), Op(or), Op(ret));
        // (id & 0xFFFF) | (id >> 27 & 15) << 16
        Body(getEnter, Op(arg0), Int(65535), Op(and), Op(arg0), Int(27), Op(shr), Int(15), Op(and), Int(16), Op(shl), Op(or), Op(ret));
        // t = id >> 24 & 7; t << 1, or Enter (1) when t is 0
        Body(getType, Op(arg0), Int(24), Op(shr), Int(7), Op(and), Int(1), Op(shl),
            Op(arg0), Int(24), Op(shr), Int(7), Op(and), Int(0), Op(Mono.Cecil.Cil.OpCodes.Ceq), Op(or), Op(ret));

        // Saves made with 1.0.38 and older: the ID was enter + (index << 16), so the entrance is short of its upper bits and
        // the index is that much too high. The junction still knows its real entrances, so such an ID can be put right.
        var old = new MethodDefinition("LimitChanger_RepairId", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, mod.TypeSystem.Int32);
        old.Parameters.Add(new ParameterDefinition("id", ParameterAttributes.None, mod.TypeSystem.Int32));
        old.Parameters.Add(new ParameterDefinition("marking", ParameterAttributes.None, fromId.Parameters[1].ParameterType));
        var il = old.Body.Instructions;
        var asIs = Op(arg0);
        Mono.Cecil.Cil.Instruction To(Mono.Cecil.Cil.OpCode o, Mono.Cecil.Cil.Instruction t) => Mono.Cecil.Cil.Instruction.Create(o, t);
        void Contains(int high)
        {
            il.Add(Op(Mono.Cecil.Cil.OpCodes.Ldarg_1)); il.Add(Op(arg0)); il.Add(Int(65535)); il.Add(Op(and));
            il.Add(Int(high << 16)); il.Add(Op(or));
            il.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, contains));
        }
        il.Add(Op(arg0)); il.Add(Int(27)); il.Add(Op(shr)); il.Add(To(Mono.Cecil.Cil.OpCodes.Brtrue, asIs));
        Contains(0); il.Add(To(Mono.Cecil.Cil.OpCodes.Brtrue, asIs));
        for (int high = 1; high <= (LimitObiektow - 1) >> 16; high++)
        {
            var next = Op(Mono.Cecil.Cil.OpCodes.Nop);
            // Indexes start at 1.
            il.Add(Op(arg0)); il.Add(Int(16)); il.Add(Op(shr)); il.Add(Int(255)); il.Add(Op(and)); il.Add(Int(high)); il.Add(To(Mono.Cecil.Cil.OpCodes.Ble, next));
            Contains(high); il.Add(To(Mono.Cecil.Cil.OpCodes.Brfalse, next));
            il.Add(Op(arg0)); il.Add(Int((high << 27) - (high << 16))); il.Add(Op(Mono.Cecil.Cil.OpCodes.Add)); il.Add(Op(ret));
            il.Add(next);
        }
        il.Add(asIs); il.Add(Op(ret));
        point.Methods.Add(old);
        var first = fromId.Body.Instructions[0]; var from = fromId.Body.GetILProcessor();
        from.InsertBefore(first, Op(arg0)); from.InsertBefore(first, Op(Mono.Cecil.Cil.OpCodes.Ldarg_1));
        from.InsertBefore(first, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, old));
        from.InsertBefore(first, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Starg, fromId.Parameters[0]));
        raport.Add("IMT: point IDs hold entrances above 65 535");
        return 4;
    }

    // IMT goes through all nodes and segments in "recalculate", "invert chevrons", theme changes and "apply to all of this
    // asset". Not BaseBuildingAssetDataExtension: its asset format stores 16-bit numbers.
    private static int LoopsImt(ModuleDefinition mod, List<string> raport)
    {
        int n = 0;
        var types = new HashSet<string> { "IMT.Mod", "IMT.Settings", "IMT.Tools.IntersectionMarkingTool" };
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
        {
            var outer = t; while (outer.DeclaringType != null) outer = outer.DeclaringType;
            if (!types.Contains(outer.FullName)) continue;
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                    if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 && i.Operand is int v && (v == 32768 || v == 36864) && i.Next != null && Porownanie(i.Next.OpCode.Code)
                        && ZmiennaLd(i.Previous, m) is Mono.Cecil.Cil.VariableDefinition counter && counter.VariableType.MetadataType != MetadataType.UInt16)
                    { i.Operand = LimitObiektow; n++; }
        }
        if (n > 0) raport.Add("IMT: loops over all nodes and segments -> " + LimitObiektow + ": " + n);
        return n;
    }

    private static int ZmienneImt(ModuleDefinition mod, List<string> raport)
    {
        if (FolderGry == null) return 0;
        int go, ni, fl;
        try
        {
            using (var gra = ModuleDefinition.ReadModule(Path.Combine(FolderGry, "Assembly-CSharp.dll")))
            {
                var it = gra.Types.First(t => t.Name == "LoadingManager").NestedTypes.First(t => t.Name.StartsWith("<LoadCustomContent>"));
                var zm = it.Methods.First(m => m.Name == "MoveNext").Body.Variables;
                var net = zm.First(v => v.VariableType.FullName == "NetInfo");
                go = zm.Last(v => v.VariableType.FullName == "UnityEngine.GameObject" && v.Index < net.Index).Index;
                ni = net.Index;
                fl = zm.First(v => v.VariableType.FullName == "System.Boolean" && v.Index > net.Index).Index;
            }
        }
        catch { return 0; }
        if (go == 47 && ni == 54 && fl == 55) return 0;
        var mapa = new Dictionary<int, int> { { 47, go }, { 54, ni }, { 55, fl } };
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody && x.Name.Contains("LoadCustomContentTranspiler")))
                foreach (var i in m.Body.Instructions)
                {
                    int v;
                    if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4_S) v = (sbyte)i.Operand;
                    else if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4) v = (int)i.Operand;
                    else continue;
                    if (!mapa.TryGetValue(v, out int nowy)) continue;
                    i.OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4; i.Operand = nowy; ile++;
                }
        if (ile > 0) raport.Add("IMT: numery zmiennych LoadCustomContent 47/54/55 → " + go + "/" + ni + "/" + fl + " (" + ile + ")");
        return ile;
    }

    // ---------- Rozmiary gry wpisane na sztywno w DOWOLNYM modzie ----------
    // Mody kopiują rozmiary gry jako liczby (new NetSegmentExt[36864], for (ushort i = 0; i < 32768; i++), id >= 36864…).
    // Po podniesieniu limitów ich tablice są za małe („Array index is out of range”), a pętle nie dochodzą do nowych numerów.
    // Podmieniamy liczbę tylko jako rozmiar tablicy albo granicę porównania; niejednoznaczne liczby (32768, 16384, 262144)
    // tylko tam, gdzie kontekst wskazuje na węzły / pojazdy / pasy. Liczniki ushort takich pętli poszerzamy do uint.
    private sealed class StalaGry { public int Nowa; public string Slowo; public StalaGry(int n, string s) { Nowa = n; Slowo = s; } }
    private static readonly Dictionary<int, StalaGry> StaleOgolne = new Dictionary<int, StalaGry>
    {
        { 36864, new StalaGry(LimitObiektow, null) },       // odcinki
        { 73728, new StalaGry(2 * LimitObiektow, null) },   // końce odcinków
        { 49152, new StalaGry(LimitObiektow, null) },       // budynki = też początek uchwytów kolorów odcinków
        { 86016, new StalaGry(2 * LimitObiektow, null) },   // początek uchwytów kolorów węzłów (RenderManager)
        { 118784, new StalaGry(3 * LimitObiektow, null) },  // początek uchwytów tras transportu
        { 32768, new StalaGry(LimitObiektow, "Node") },     // węzły
        { 16384, new StalaGry(LimitObiektow, "Vehicle") },  // pojazdy
        { 262144, new StalaGry(LimitPasow, "Lane") },       // pasy
    };

    private static bool Porownanie(Mono.Cecil.Cil.Code c) =>
        c == Mono.Cecil.Cil.Code.Blt || c == Mono.Cecil.Cil.Code.Blt_S || c == Mono.Cecil.Cil.Code.Blt_Un || c == Mono.Cecil.Cil.Code.Blt_Un_S ||
        c == Mono.Cecil.Cil.Code.Ble || c == Mono.Cecil.Cil.Code.Ble_S || c == Mono.Cecil.Cil.Code.Ble_Un || c == Mono.Cecil.Cil.Code.Ble_Un_S ||
        c == Mono.Cecil.Cil.Code.Bge || c == Mono.Cecil.Cil.Code.Bge_S || c == Mono.Cecil.Cil.Code.Bge_Un || c == Mono.Cecil.Cil.Code.Bge_Un_S ||
        c == Mono.Cecil.Cil.Code.Bgt || c == Mono.Cecil.Cil.Code.Bgt_S || c == Mono.Cecil.Cil.Code.Bgt_Un || c == Mono.Cecil.Cil.Code.Bgt_Un_S ||
        c == Mono.Cecil.Cil.Code.Clt || c == Mono.Cecil.Cil.Code.Clt_Un || c == Mono.Cecil.Cil.Code.Cgt || c == Mono.Cecil.Cil.Code.Cgt_Un;

    // Zmienna lokalna wczytywana instrukcją (ldloc*), albo null.
    private static Mono.Cecil.Cil.VariableDefinition ZmiennaLd(Mono.Cecil.Cil.Instruction i, MethodDefinition m)
    {
        if (i == null) return null;
        var v = m.Body.Variables;
        switch (i.OpCode.Code)
        {
            case Mono.Cecil.Cil.Code.Ldloc_0: return v.Count > 0 ? v[0] : null;
            case Mono.Cecil.Cil.Code.Ldloc_1: return v.Count > 1 ? v[1] : null;
            case Mono.Cecil.Cil.Code.Ldloc_2: return v.Count > 2 ? v[2] : null;
            case Mono.Cecil.Cil.Code.Ldloc_3: return v.Count > 3 ? v[3] : null;
            case Mono.Cecil.Cil.Code.Ldloc: case Mono.Cecil.Cil.Code.Ldloc_S: return i.Operand as Mono.Cecil.Cil.VariableDefinition;
        }
        return null;
    }

    private static Mono.Cecil.Cil.VariableDefinition ZmiennaSt(Mono.Cecil.Cil.Instruction i, MethodDefinition m)
    {
        if (i == null) return null;
        var v = m.Body.Variables;
        switch (i.OpCode.Code)
        {
            case Mono.Cecil.Cil.Code.Stloc_0: return v.Count > 0 ? v[0] : null;
            case Mono.Cecil.Cil.Code.Stloc_1: return v.Count > 1 ? v[1] : null;
            case Mono.Cecil.Cil.Code.Stloc_2: return v.Count > 2 ? v[2] : null;
            case Mono.Cecil.Cil.Code.Stloc_3: return v.Count > 3 ? v[3] : null;
            case Mono.Cecil.Cil.Code.Stloc: case Mono.Cecil.Cil.Code.Stloc_S: return i.Operand as Mono.Cecil.Cil.VariableDefinition;
        }
        return null;
    }

    // Licznik „x++ > stała” (post-inkrementacja): ldloc x; dup; ldc.i4.1; add; stloc x – porównywana jest stara wartość
    // ze stosu. Tak wyglądają strażniki pętli, np. Transfer Manager CE: if (iLoopCount++ > NetManager.MAX_NODE_COUNT) break.
    private static bool PoInkrementacji(Mono.Cecil.Cil.Instruction p, MethodDefinition m)
    {
        var zm = ZmiennaSt(p, m);
        var add = p?.Previous;
        if (zm == null || add == null || add.OpCode.Code != Mono.Cecil.Cil.Code.Add || Stala(add.Previous) != 1) return false;
        var dup = add.Previous.Previous;
        return dup != null && dup.OpCode.Code == Mono.Cecil.Cil.Code.Dup && ZmiennaLd(dup.Previous, m) == zm;
    }

    // Czy metoda / jej klasa / cokolwiek, do czego się odwołuje, ma w nazwie słowo (np. „Node”).
    private static bool Kontekst(MethodDefinition m, string slowo)
    {
        if (m.Name.Contains(slowo) || m.DeclaringType.FullName.Contains(slowo)) return true;
        foreach (var i in m.Body.Instructions)
        {
            if (i.Operand is MemberReference r && r.FullName.Contains(slowo)) return true;
        }
        return false;
    }

    // Pole, do którego trafia nowa tablica (newarr → [dup…] stfld/stsfld), albo null.
    private static string PoleTablicy(Mono.Cecil.Cil.Instruction newarr)
    {
        var n = newarr.Next;
        if (n != null && (n.OpCode.Code == Mono.Cecil.Cil.Code.Stfld || n.OpCode.Code == Mono.Cecil.Cil.Code.Stsfld)) return ((FieldReference)n.Operand).Name;
        return null;
    }

    // KianCommons.FastSegmentList (Adaptive Networks, Node Controller…): numery odcinków w „fixed ushort segments_[8]”.
    // Po poszerzeniu Add/indeksator mają uint, ale zapis/odczyt bufora zostaje 16-bitowy (stind.i2/ldind.u2, krok 2),
    // więc odcinek o numerze > 65 535 wracał obcięty (inny odcinek – złe połączenia pasów DirectConnect).
    // Bufor → 8 × uint (32 bajty), krok 4, stind.i4/ldind.u4.
    private static int KianFastSegmentList(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types).Where(x => x.FullName == "KianCommons.FastSegmentList"))
        {
            var bufor = t.NestedTypes.FirstOrDefault(x => x.Name.EndsWith("e__FixedBuffer"));
            var el = bufor?.Fields.FirstOrDefault(f => f.Name == "FixedElementField");
            if (el == null || el.FieldType.MetadataType != MetadataType.UInt16) continue;
            // Tylko gdy przeróbka poszerzyła numery w tej strukturze (Add(uint)).
            if (!t.Methods.Any(m => m.Name == "Add" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.UInt32)) continue;
            el.FieldType = mod.TypeSystem.UInt32;
            bufor.ClassSize = bufor.ClassSize * 2;
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                foreach (var p in m.Parameters) if (p.ParameterType.MetadataType == MetadataType.UInt16) p.ParameterType = mod.TypeSystem.UInt32;
                if (m.ReturnType.MetadataType == MetadataType.UInt16) m.ReturnType = mod.TypeSystem.UInt32;
                bool poBuforze = false;
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldflda && i.Operand is FieldReference fr && fr.Name == "FixedElementField")
                    { i.Operand = mod.ImportReference(el); poBuforze = true; continue; }
                    if (!poBuforze) continue;
                    if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4_2 && i.Next?.OpCode.Code == Mono.Cecil.Cil.Code.Mul) { i.OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_4; ile++; }
                    else if (i.OpCode.Code == Mono.Cecil.Cil.Code.Stind_I2) { i.OpCode = Mono.Cecil.Cil.OpCodes.Stind_I4; poBuforze = false; }
                    else if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldind_U2) { i.OpCode = Mono.Cecil.Cil.OpCodes.Ldind_U4; poBuforze = false; }
                }
            }
            foreach (var p in t.Properties.Where(x => x.PropertyType.MetadataType == MetadataType.UInt16)) p.PropertyType = mod.TypeSystem.UInt32;
        }
        if (ile > 0) raport.Add("KianCommons FastSegmentList: numery odcinków w buforze 16 → 32 bity (" + ile + ")");
        return ile;
    }

    // Improved Public Transport 3 has a copy of Stops and Stations: people waiting at a stop are counted in ushort[32768]
    // indexed by node number, and citizens are visited in 16 steps of 4096. The field name says nothing about nodes, so the
    // general rule misses it: a stop on node 32 768 or higher -> IndexOutOfRangeException in OnBeforeSimulationTick.
    // The standalone mod is handled at run time (ZgodnoscPrzystanki); IPT 4 counts in its own way and skips such stops.
    private static int PassengerLimiter(ModuleDefinition mod, List<string> raport)
    {
        int n = 0;
        if (mod.Assembly?.Name.Name != "ImprovedPublicTransport3") return 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types).Where(x => x.FullName == "StopsAndStations.PassengerCountLimiter"))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4 || !(i.Operand is int v)) continue;
                    if (v == 32768 && i.Next?.OpCode.Code == Mono.Cecil.Cil.Code.Newarr) { i.Operand = LimitObiektow; n++; }
                    else if (v == 4096 && i.Next?.OpCode.Code == Mono.Cecil.Cil.Code.Mul) { i.Operand = LimitObiektow / 16; n++; }
                }
        if (n > 0) raport.Add("IPT 3: people waiting per node -> " + LimitObiektow + ": " + n);
        return n;
    }

    public static int StaleOgolneModu(ModuleDefinition mod, List<string> raport)
    {
        int ile = KianFastSegmentList(mod, raport) + PassengerLimiter(mod, raport), petli = 0;
        var licz = new Dictionary<int, int>();
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                var poszerz = new HashSet<Mono.Cecil.Cil.VariableDefinition>();
                foreach (var i in m.Body.Instructions)
                {
                    // 13.12 (GitHub #9): bufor zapisu liczony jako wielokrotność odcinków – Traffic Congestion Report:
                    // new byte[221184] (= 6 × 36 864: ushort+byte+ushort+byte na odcinek). Jego tablice na odcinki rosły,
                    // bufor nie → „Array index is out of range” przy zapisie. Tablica bajtów k × 36 864 (k 3–16) → k × nowy limit.
                    if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 && i.Operand is int wb && wb % 36864 == 0 && wb / 36864 >= 3 && wb / 36864 <= 16
                        && i.Next?.OpCode.Code == Mono.Cecil.Cil.Code.Newarr && ((TypeReference)i.Next.Operand).MetadataType == MetadataType.Byte)
                    {
                        i.Operand = wb / 36864 * LimitObiektow;
                        ile++;
                        licz[wb] = licz.TryGetValue(wb, out var lb) ? lb + 1 : 1;
                        continue;
                    }
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4 || !(i.Operand is int v) || !StaleOgolne.TryGetValue(v, out var s)) continue;
                    var nast = i.Next?.OpCode.Code;
                    if (nast == null) continue;
                    bool ok = false;
                    // Liczby charakterystyczne (36864, 73728, 49152, uchwyty) – wszędzie poza operacjami bitowymi.
                    if (s.Slowo == null && nast != Mono.Cecil.Cil.Code.And && nast != Mono.Cecil.Cil.Code.Or && nast != Mono.Cecil.Cil.Code.Xor)
                    {
                        ok = true;
                        var zmi = ZmiennaLd(i.Previous, m);
                        if (Porownanie(nast.Value) && zmi != null && zmi.VariableType.MetadataType == MetadataType.UInt16 && s.Nowa > 65535) poszerz.Add(zmi);
                    }
                    else if (nast == Mono.Cecil.Cil.Code.Newarr)
                    {
                        string el = ((TypeReference)i.Next.Operand).Name, pole = PoleTablicy(i.Next) ?? "";
                        ok = s.Slowo == null || el.Contains(s.Slowo) || pole.Contains(s.Slowo);
                    }
                    else if (nast == Mono.Cecil.Cil.Code.Newobj && i.Next.Operand is MethodReference ctor && ctor.DeclaringType.FullName == "System.Collections.BitArray")
                    {
                        // Mapa bitów „1 bit na obiekt”: new BitArray(NetManager.MAX_NODE_COUNT) (Transfer Manager CE,
                        // PathDistance.m_visited). Za mała → ArgumentOutOfRangeException dla węzłów ≥ 32 768.
                        string pole = i.Next.Next != null && (i.Next.Next.OpCode.Code == Mono.Cecil.Cil.Code.Stfld || i.Next.Next.OpCode.Code == Mono.Cecil.Cil.Code.Stsfld)
                            ? ((FieldReference)i.Next.Next.Operand).Name : "";
                        ok = s.Slowo == null || pole.Contains(s.Slowo) || Kontekst(m, s.Slowo);
                    }
                    else if (Porownanie(nast.Value))
                    {
                        // Porównanie z numerem: przed stałą wczytana zmienna/argument liczbowy.
                        var p = i.Previous;
                        string kp = p?.OpCode.Code.ToString() ?? "";
                        bool liczba = p != null && (ZmiennaLd(p, m) != null || kp.StartsWith("Ldarg") || kp.StartsWith("Ldind") || kp == "Ldfld" || kp == "Ldsfld" || kp.StartsWith("Conv") ||
                                                    (ZmiennaSt(p, m) != null && p.Previous?.OpCode.Code == Mono.Cecil.Cil.Code.Dup) || PoInkrementacji(p, m));
                        ok = liczba && (s.Slowo == null || Kontekst(m, s.Slowo));
                        var zm = ZmiennaLd(p, m);
                        if (ok && zm != null && zm.VariableType.MetadataType == MetadataType.UInt16 && s.Nowa > 65535) poszerz.Add(zm);
                    }
                    if (!ok) continue;
                    i.Operand = s.Nowa;
                    ile++;
                    licz[v] = (licz.TryGetValue(v, out var n) ? n : 0) + 1;
                }
                // Pętle ushort po długości tablicy (i < tab.Length): ldloc v; …; ldlen; conv.i4; blt
                foreach (var i in m.Body.Instructions)
                {
                    if (!Porownanie(i.OpCode.Code)) continue;
                    var p = i.Previous;
                    if (p != null && p.OpCode.Code == Mono.Cecil.Cil.Code.Conv_I4) p = p.Previous;
                    if (p == null || p.OpCode.Code != Mono.Cecil.Cil.Code.Ldlen) continue;
                    p = p.Previous;
                    while (p != null && (p.OpCode.Code == Mono.Cecil.Cil.Code.Ldfld || p.OpCode.Code == Mono.Cecil.Cil.Code.Ldsfld || p.OpCode.Code.ToString().StartsWith("Ldarg") || ZmiennaLd(p, m)?.VariableType.IsArray == true))
                    {
                        var z = ZmiennaLd(p, m);
                        if (z != null && z.VariableType.MetadataType == MetadataType.UInt16) break;
                        p = p.Previous;
                    }
                    var zm = ZmiennaLd(p, m);
                    if (zm != null && zm.VariableType.MetadataType == MetadataType.UInt16) poszerz.Add(zm);
                }
                // Zmienne z adresem (ldloca) zostawiamy – zmiana typu zepsułaby ref ushort.
                foreach (var i in m.Body.Instructions)
                    if ((i.OpCode.Code == Mono.Cecil.Cil.Code.Ldloca || i.OpCode.Code == Mono.Cecil.Cil.Code.Ldloca_S) && i.Operand is Mono.Cecil.Cil.VariableDefinition va) poszerz.Remove(va);
                foreach (var zm in poszerz)
                {
                    zm.VariableType = mod.TypeSystem.UInt32;
                    // Przycięcie do 16 bitów przed zapisem (i++ na ushort) – zamiana na nop (zachowuje cele skoków).
                    foreach (var i in m.Body.Instructions)
                        if ((i.OpCode.Code == Mono.Cecil.Cil.Code.Conv_U2 || i.OpCode.Code == Mono.Cecil.Cil.Code.Conv_I2) && ZmiennaSt(i.Next, m) == zm)
                        Rzutowanie16.Usun(i);
                    petli++;
                }
            }
        if (ile + petli > 0)
            raport.Add("Rozmiary gry → limity: " + string.Join(", ", licz.Select(kv => kv.Key + "×" + kv.Value).ToArray()) + (petli > 0 ? "; liczniki pętli ushort→uint: " + petli : ""));
        return ile + petli;
    }

    // Mapy bitowe „1 bit na obiekt” (new ulong[36864/64] itd.): odcinki 576, końce odcinków 1152, węzły 512, budynki 768.
    // 576/1152/768 są charakterystyczne przy new ulong[]; 512 tylko gdy pole/metoda dotyczy węzłów.
    private static int MapyBitowe(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Newarr || !(i.Operand is TypeReference et) || et.MetadataType != MetadataType.UInt64) continue;
                    var c = i.Previous;
                    if (c == null || c.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4 || !(c.Operand is int v)) continue;
                    string pole = PoleTablicy(i) ?? "";
                    int nowa = 0;
                    if (v == 576) nowa = LimitObiektow / 64;
                    else if (v == 1152) nowa = 2 * LimitObiektow / 64;
                    else if (v == 768) nowa = LimitObiektow / 64;
                    else if (v == 512 && (pole.IndexOf("Node", StringComparison.OrdinalIgnoreCase) >= 0 || Kontekst(m, "Node"))) nowa = LimitObiektow / 64;
                    if (nowa == 0) continue;
                    c.Operand = nowa;
                    ile++;
                }
        if (ile > 0) raport.Add("Mapy bitowe obiektów → limity: " + ile);
        return ile;
    }

    // Mody czytają pola gry przez refleksję i rozpakowują je jako ushort: (ushort)pole.GetValue(narzedzie) – np. Extra
    // Landscaping Tools: TreeTool.m_upgradeSegment. W pełnym trybie to pole ma typ uint → InvalidCastException przy każdym
    // OnGUI narzędzia. Zamieniamy „unbox.any UInt16” po GetValue/Invoke na Convert.ToUInt32(object) + conv.u2 – działa dla
    // obu typów (ushort i uint), więc jest bezpieczne także dla pól, które nie zostały poszerzone.
    public static int RozpakowanieRefleksji(ModuleDefinition mod)
    {
        if (mod.Assembly?.Name.Name?.StartsWith("LimityBezGranic") == true || mod.Assembly?.Name.Name?.StartsWith("Watki") == true) return 0;
        int ile = 0;
        MethodReference konw = null;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                var lista = m.Body.Instructions.ToList();
                foreach (var i in lista)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Unbox_Any || !(i.Operand is TypeReference tr) || tr.MetadataType != MetadataType.UInt16) continue;
                    if (!(i.Previous?.Operand is MethodReference mr)) continue;
                    string typ = mr.DeclaringType.FullName;
                    bool refl = (mr.Name == "GetValue" && (typ == "System.Reflection.FieldInfo" || typ == "System.Reflection.PropertyInfo")) ||
                                (mr.Name == "Invoke" && (typ == "System.Reflection.MethodBase" || typ == "System.Reflection.MethodInfo"));
                    if (!refl) continue;
                    if (konw == null) konw = mod.ImportReference(typeof(Convert).GetMethod("ToUInt32", new[] { typeof(object) }));
                    i.OpCode = Mono.Cecil.Cil.OpCodes.Call;
                    i.Operand = konw;
                    m.Body.GetILProcessor().InsertAfter(i, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Conv_U2));
                    ile++;
                }
            }
        return ile;
    }

    public static int StaleZnanychModow(ModuleDefinition mod, List<string> raport)
    {
        if (mod.Assembly?.Name.Name?.StartsWith("LimityBezGranic") == true || mod.Assembly?.Name.Name?.StartsWith("Watki") == true) return 0;
        return MapyBitowe(mod, raport) + NumeryZMapBitowych(mod, raport) + StaleZnanychModowBezMap(mod, raport);
    }

    // Numer obiektu odtwarzany z mapy bitowej: ushort id = (ushort)((j << 6) | k)  (albo j * 64 + k).
    // Mapy bitowe są już powiększone (MapyBitowe / dopasowanie w modzie), więc numer bywa > 65535 – zmienna ushort
    // obcinała go (TM:PE GeometryManager: zmienione odcinki > 65535 trafiały na zły odcinek → nowe drogi bez prędkości,
    // strzałek i tras). Poszerzamy taką zmienną do uint i usuwamy przycięcie; dla numerów < 65536 nic się nie zmienia.
    private static int NumeryZMapBitowych(ModuleDefinition mod, List<string> raport)
    {
        int ile = 0;
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                var poszerz = new HashSet<Mono.Cecil.Cil.VariableDefinition>();
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Conv_U2) continue;
                    var zm = ZmiennaSt(i.Next, m);
                    if (zm == null || zm.VariableType.MetadataType != MetadataType.UInt16) continue;
                    var p = i.Previous;
                    if (p == null || (p.OpCode.Code != Mono.Cecil.Cil.Code.Or && p.OpCode.Code != Mono.Cecil.Cil.Code.Add)) continue;
                    var q = p.Previous;
                    for (int k = 0; k < 6 && q != null; k++, q = q.Previous)
                        if ((q.OpCode.Code == Mono.Cecil.Cil.Code.Shl && Stala(q.Previous) == 6) || (q.OpCode.Code == Mono.Cecil.Cil.Code.Mul && Stala(q.Previous) == 64))
                        { poszerz.Add(zm); break; }
                }
                if (poszerz.Count == 0) continue;
                foreach (var i in m.Body.Instructions)
                    if ((i.OpCode.Code == Mono.Cecil.Cil.Code.Ldloca || i.OpCode.Code == Mono.Cecil.Cil.Code.Ldloca_S) && i.Operand is Mono.Cecil.Cil.VariableDefinition va) poszerz.Remove(va);
                foreach (var zm in poszerz)
                {
                    zm.VariableType = mod.TypeSystem.UInt32;
                    foreach (var i in m.Body.Instructions)
                        if ((i.OpCode.Code == Mono.Cecil.Cil.Code.Conv_U2 || i.OpCode.Code == Mono.Cecil.Cil.Code.Conv_I2) && ZmiennaSt(i.Next, m) == zm)
                        Rzutowanie16.Usun(i);
                    ile++;
                }
            }
        if (ile > 0) raport.Add("Numery z map bitowych ushort → uint: " + ile);
        return ile;
    }

    private static int Stala(Mono.Cecil.Cil.Instruction i)
    {
        if (i == null) return int.MinValue;
        switch (i.OpCode.Code)
        {
            case Mono.Cecil.Cil.Code.Ldc_I4_1: return 1;
            case Mono.Cecil.Cil.Code.Ldc_I4_6: return 6;
            case Mono.Cecil.Cil.Code.Ldc_I4_S: return (sbyte)i.Operand;
            case Mono.Cecil.Cil.Code.Ldc_I4: return (int)i.Operand;
        }
        return int.MinValue;
    }

    private static int StaleZnanychModowBezMap(ModuleDefinition mod, List<string> raport)
    {
        // Nasz własny mod (i jego pomocnicy): jego liczby to WARTOŚCI Z GRY do wyszukania (reguły „49152 → limit”),
        // a nie rozmiary – podmiana zepsułaby reguły (np. „262144 → 262144” i pętla chirpera zostawała na 49152).
        if (mod.Assembly?.Name.Name?.StartsWith("LimityBezGranic") == true || mod.Assembly?.Name.Name?.StartsWith("Watki") == true) return 0;
        if (mod.Assembly?.Name.Name == "ImprovedPublicTransport2") return StaleIpt2(mod, raport);
        if (mod.Assembly?.Name.Name == "IntersectionMarkingTool") return StaleImt(mod, raport);
        if (mod.Assembly?.Name.Name == "PropControl") return StalePropControl(mod, raport) + StaleOgolneModu(mod, raport);
        if (mod.Assembly?.Name.Name == "RoadMishaps") return StaleRoadMishaps(mod, raport) + StaleOgolneModu(mod, raport);
        if (mod.Assembly?.Name.Name == "LightAndShade") return StaleLightAndShade(mod, raport) + StaleOgolneModu(mod, raport);
        if (mod.Assembly?.Name.Name != "TrafficManager") return StaleOgolneModu(mod, raport);
        int ile = 0;
        var licz = new Dictionary<int, int>();
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
        {
            string typ = t.Name;
            for (var d = t.DeclaringType; d != null; d = d.DeclaringType) typ = d.Name; // klasy zagnieżdżone (lambdy) → klasa zewnętrzna
            bool bezWezlow = BezWezlowTmpe.Contains(typ) || BezWezlowTmpe.Contains(t.Name);
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4) continue;
                    int v = (int)i.Operand;
                    // Pasy i jednostki ścieżek (262 144 w grze → 1 048 576 u nas) oraz trasy końców pasów (2 × pasy). Te same
                    // liczby to też wartości ExtVehicleType i flagi węzłów – tylko tablice, granice pętli i indeks w RoutingManager.
                    if (v == 262144 || v == 524288)
                    {
                        var nast = i.Next?.OpCode.Code.ToString() ?? "";
                        bool rozmiar = nast == "Newarr" || nast.StartsWith("Blt") || nast.StartsWith("Ble") || nast.StartsWith("Bge") ||
                                       nast.StartsWith("Bgt") || nast.StartsWith("Clt") || nast.StartsWith("Cgt") ||
                                       (typ == "RoutingManager" && m.Name == "GetLaneEndRoutingIndex" && nast.StartsWith("Br"));
                        if (!rozmiar || (v == 524288 && typ != "RoutingManager") || typ == "ExtVehicleManager") continue;
                        i.Operand = v == 262144 ? LimitPasow : 2 * LimitPasow;
                        ile++;
                        licz[v] = (licz.TryGetValue(v, out var np) ? np : 0) + 1;
                        continue;
                    }
                    if (!StaleTmpe.TryGetValue(v, out var nowa)) continue;
                    // 32768/16384 bywają też flagami (and/or) i liczbami w obliczeniach – podmieniamy je tylko jako rozmiar:
                    // tworzenie tablicy/bufora albo granica pętli (porównanie).
                    if (v == 32768 || v == 16384)
                    {
                        if (bezWezlow) continue;
                        var nast = i.Next?.OpCode.Code.ToString() ?? "";
                        bool rozmiar = nast == "Newarr" || nast == "Newobj" || nast.StartsWith("Blt") || nast.StartsWith("Ble") ||
                                       nast.StartsWith("Bge") || nast.StartsWith("Bgt") || nast.StartsWith("Clt") || nast.StartsWith("Cgt");
                        if (!rozmiar) continue;
                    }
                    i.Operand = nowa;
                    ile++;
                    licz[v] = (licz.TryGetValue(v, out var n) ? n : 0) + 1;
                }
        }
        if (ile > 0) raport.Add("TM:PE: rozmiary gry → " + LimitObiektow + ": " + string.Join(", ", licz.Select(kv => kv.Key + "×" + kv.Value).ToArray()));
        return ile;
    }

    private static TypeReference Poszerzony(TypeReference wzor, TypeReference stary, ModuleDefinition mod)
    {
        // wzor = typ z implementacji (uint), stary = typ w interfejsie (ushort); tylko ushort→uint, ushort[]→uint[], ref ushort→ref uint.
        if (stary.MetadataType == MetadataType.UInt16 && wzor.MetadataType == MetadataType.UInt32) return mod.TypeSystem.UInt32;
        if (stary is ByReferenceType sb && wzor is ByReferenceType wb) { var e = Poszerzony(wb.ElementType, sb.ElementType, mod); return e == sb.ElementType ? stary : new ByReferenceType(e); }
        if (stary is ArrayType sa && wzor is ArrayType wa) { var e = Poszerzony(wa.ElementType, sa.ElementType, mod); return e == sa.ElementType ? stary : new ArrayType(e); }
        return stary;
    }

    private static int WyrownajInterfejsy(List<ModuleDefinition> moduly, HashSet<ModuleDefinition> zmienione)
    {
        int ile = 0;
        var typyWg = moduly.SelectMany(m => AnalizaId.Wszystkie(m.Types)).GroupBy(t => t.FullName).ToDictionary(g => g.Key, g => g.First());
        var zmianyMetod = new Dictionary<string, MethodDefinition>(); // klucz odwołania → poszerzona definicja interfejsu
        foreach (var mod in moduly)
            foreach (var t in AnalizaId.Wszystkie(mod.Types).Where(x => x.HasInterfaces))
                foreach (var ii in t.Interfaces)
                {
                    var nazwa = ii.InterfaceType is GenericInstanceType g ? g.ElementType.FullName : ii.InterfaceType.FullName;
                    if (!typyWg.TryGetValue(nazwa, out var iface) || iface.Module == mod || !iface.IsInterface) continue;
                    foreach (var im in iface.Methods)
                    {
                        // Przeciążenia (np. GetEnd(uint,bool) i GetEnd(uint,ushort)): typy parametrów zgodne z dokładnością do ushort/uint.
                        bool Zgodne(MethodDefinition x) => x.Parameters.Count == im.Parameters.Count &&
                            Enumerable.Range(0, x.Parameters.Count).All(k => x.Parameters[k].ParameterType.FullName.Replace("System.UInt32", "System.UInt16") ==
                                                                             im.Parameters[k].ParameterType.FullName.Replace("System.UInt32", "System.UInt16"));
                        var impl = t.Methods.FirstOrDefault(x => x.Overrides.Any(o => o.Name == im.Name && o.DeclaringType.Name == im.DeclaringType.Name) && Zgodne(x))
                                   ?? t.Methods.FirstOrDefault(x => x.IsVirtual && x.Name == im.Name && Zgodne(x));
                        if (impl == null) continue;
                        // Kierunek odwrotny: interfejs ma już uint, implementacja została przy ushort → poszerzamy implementację.
                        var zw = Poszerzony(im.ReturnType, impl.ReturnType, mod);
                        if (zw != impl.ReturnType) { impl.ReturnType = zw; zmienione.Add(mod); ile++; }
                        for (int k = 0; k < impl.Parameters.Count && k < im.Parameters.Count; k++)
                        {
                            var np = Poszerzony(im.Parameters[k].ParameterType, impl.Parameters[k].ParameterType, mod);
                            if (np != impl.Parameters[k].ParameterType) { impl.Parameters[k].ParameterType = np; zmienione.Add(mod); ile++; }
                        }
                        bool zm = false;
                        var nowyZwrot = Poszerzony(impl.ReturnType, im.ReturnType, iface.Module);
                        if (nowyZwrot != im.ReturnType) { im.ReturnType = nowyZwrot; zm = true; }
                        for (int k = 0; k < im.Parameters.Count; k++)
                        {
                            var np = Poszerzony(impl.Parameters[k].ParameterType, im.Parameters[k].ParameterType, iface.Module);
                            if (np != im.Parameters[k].ParameterType) { im.Parameters[k].ParameterType = np; zm = true; }
                        }
                        if (!zm) continue;
                        ile++;
                        zmienione.Add(iface.Module);
                        zmianyMetod[iface.FullName + "::" + im.Name + "/" + im.Parameters.Count] = im;
                        // Właściwość interfejsu (np. SegmentId) – typ jak getter.
                        foreach (var p in iface.Properties.Where(p => p.GetMethod == im)) p.PropertyType = im.ReturnType;
                    }
                }
        if (zmianyMetod.Count == 0) return 0;
        // Odwołania (MemberRef) do poszerzonych metod interfejsu we wszystkich DLL moda.
        foreach (var mod in moduly)
            foreach (var m in AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (!(i.Operand is MethodReference mr) || mr is MethodDefinition) continue;
                    var dt = mr.DeclaringType is GenericInstanceType g ? g.ElementType.FullName : mr.DeclaringType.FullName;
                    if (!zmianyMetod.TryGetValue(dt + "::" + mr.Name + "/" + mr.Parameters.Count, out var def)) continue;
                    var nz = Poszerzony(def.ReturnType, mr.ReturnType, mod);
                    if (nz != mr.ReturnType) { mr.ReturnType = nz; zmienione.Add(mod); }
                    for (int k = 0; k < mr.Parameters.Count; k++)
                    {
                        var np = Poszerzony(def.Parameters[k].ParameterType, mr.Parameters[k].ParameterType, mod);
                        if (np != mr.Parameters[k].ParameterType) { mr.Parameters[k].ParameterType = np; zmienione.Add(mod); }
                    }
                }
        return ile;
    }

    private static readonly HashSet<string> ZestawyGry = new HashSet<string> { "Assembly-CSharp", "ICities", "ColossalManaged", "Assembly-CSharp-firstpass" };

    private static void ObceNieId(AnalizaId a, ModuleDefinition mod, HashSet<string> kluczeGry)
    {
        void Oznacz(string klucz) { if (!kluczeGry.Contains(klucz) && !kluczeGry.Contains(AnalizaId.Element(klucz))) a.Polacz(klucz, "OBCE"); }
        bool ZGry(MemberReference m)
        {
            var s = m.DeclaringType?.Scope;
            string nazwa = s is AssemblyNameReference an ? an.Name : s is ModuleDefinition md ? md.Assembly?.Name.Name : null;
            return nazwa != null && ZestawyGry.Contains(nazwa);
        }
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    if (i.Operand is FieldReference fr && !(fr is FieldDefinition) && ZGry(fr) && (AnalizaId.Ushort(fr.FieldType) || AnalizaId.UshortTab(fr.FieldType)))
                        Oznacz(AnalizaId.Pole(fr));
                    else if (i.Operand is MethodReference mr && !(mr is MethodDefinition) && ZGry(mr) && !AnalizaId.Kolekcja(mr.DeclaringType) &&
                             !(mr.DeclaringType is GenericInstanceType g && g.ElementType.Name == "Array16`1"))
                    {
                        for (int k = 0; k < mr.Parameters.Count; k++)
                            if (AnalizaId.Ushort(mr.Parameters[k].ParameterType) || AnalizaId.UshortTab(mr.Parameters[k].ParameterType)) Oznacz(AnalizaId.Param(mr, k));
                        if (AnalizaId.Ushort(mr.ReturnType) || AnalizaId.UshortTab(mr.ReturnType)) Oznacz(AnalizaId.Zwrot(mr));
                    }
                }
    }

    // Nazwy parametrów-numerów gry bez rozróżniania wielkości liter (vehicleID w grze ↔ vehicleId w TM:PE) – tylko dla delegatów.
    private static HashSet<string> nazwyBezWielkosci;
    private static HashSet<string> zrodloNazw;
    private static HashSet<string> NazwyBezWielkosci()
    {
        if (nazwyBezWielkosci == null || !ReferenceEquals(zrodloNazw, NazwyLatek))
        {
            nazwyBezWielkosci = new HashSet<string>(NazwyLatek, StringComparer.OrdinalIgnoreCase);
            zrodloNazw = NazwyLatek;
        }
        return nazwyBezWielkosci;
    }

    private static string PrzyrostekLatki(string nazwa)
    {
        foreach (var p in new[] { "Prefix", "Postfix", "Finalizer" })
            if (nazwa.Length > p.Length && nazwa.EndsWith(p, StringComparison.Ordinal)) return nazwa.Substring(0, nazwa.Length - p.Length);
        return null;
    }

    // Harmony parameters given by number (ushort __0, __1...). The name says nothing about the meaning. First pass: an attribute
    // names the patched method and the game has a number of an object there. Second pass (after the mod was analysed once): all
    // others passed by value, unless the mod uses the value as something else, e.g. a number of a transport line. Harmony loads
    // the argument as it is, so a uint is right there also for a 16-bit value. "ref ushort" stays: its size must be the size
    // of the parameter in the game.
    private static int NumberedParameters(AnalizaId a, ModuleDefinition mod, bool known)
    {
        string name = mod.Assembly?.Name.Name ?? "";
        if (name.StartsWith("LimityBezGranic") || name == "Watki" || name == "Wczytywanie" || !mod.AssemblyReferences.Any(r => r.Name.Contains("Harmony"))) return 0;
        int count = 0;
        foreach (var m in AnalizaId.Wszystkie(mod.Types).SelectMany(t => t.Methods).Where(x => x.IsStatic))
            foreach (var p in m.Parameters)
            {
                if (p.Name == null || !p.Name.StartsWith("__") || !AnalizaId.Ushort(p.ParameterType) || !int.TryParse(p.Name.Substring(2), out int k)) continue;
                bool? number = NumberInGame(a, m, k); string slot = AnalizaId.Param(m, p.Index);
                if (number == true || (!known && number == null && !(p.ParameterType is ByReferenceType))) a.Polacz(slot, AnalizaId.Korzen);
                if (a.JestId(slot)) count++;
            }
        return count;
    }

    // Is parameter k of the game method named by [HarmonyPatch] a number of an object? null = no attribute or no such method.
    private static bool? NumberInGame(AnalizaId a, MethodDefinition patch, int k)
    {
        TypeReference type = null; string method = null;
        foreach (var c in patch.DeclaringType.CustomAttributes.Concat(patch.CustomAttributes).Where(c => c.AttributeType.Name == "HarmonyPatch"))
            foreach (var x in c.ConstructorArguments) { if (x.Value is TypeReference t) type = t; else if (x.Value is string s) method = s; }
        if (type == null || method == null) return null;
        try
        {
            var found = type.Resolve()?.Methods.Where(x => x.Name == method && k < x.Parameters.Count && AnalizaId.Ushort(x.Parameters[k].ParameterType)).ToList();
            if (found == null || found.Count == 0) return null;
            if (found.All(x => a.JestId(AnalizaId.Param(x, k)))) return true;
            return found.Any(x => a.JestId(AnalizaId.Param(x, k))) ? (bool?)null : false;
        }
        catch { return null; }
    }

    // Łatki Harmony: parametry ushort nazwane jak numer postaci w grze (Harmony wiąże je po nazwie z oryginałem).
    private static void ZiarnaLatek(AnalizaId a, ModuleDefinition mod)
    {
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods)
            {
                // Delegaty też: mody wiążą je przez refleksję z metodami gry (AccessTools.MethodDelegate, Delegate.CreateDelegate –
                // np. TM:PE FindParkingSpaceRoadSideDelegate(ushort ignoreParked…)); typy parametrów muszą się zgadzać z poszerzoną grą.
                bool delegat = (m.Name == "Invoke" || m.Name == "BeginInvoke") && t.BaseType?.FullName == "System.MulticastDelegate";
                // Łatki zakładane własnym pomocnikiem (IPT 4: PatchUtil.Patch(…, nameof(GetNextStopPrefix))) – bez atrybutu,
                // nazwane „<metoda gry>Prefix/Postfix/Finalizer”.
                string oryginal = PrzyrostekLatki(m.Name);
                bool latka = delegat || m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer" || oryginal != null ||
                             m.CustomAttributes.Any(c => c.AttributeType.Name.StartsWith("Harmony")) ||
                             m.Parameters.Any(p => TypyLatek.Contains(p.ParameterType.GetElementType().Name));
                if (!latka) continue;
                // __result: typ zwracany oryginału – tylko gdy nazwa metody gry jednoznacznie zwraca numer obiektu.
                if (oryginal != null && NazwyZwrotowLatek.Contains(oryginal))
                    for (int i = 0; i < m.Parameters.Count; i++)
                        if (m.Parameters[i].Name == "__result" && AnalizaId.Ushort(m.Parameters[i].ParameterType))
                            a.Polacz(AnalizaId.Param(m, i), AnalizaId.Korzen);
                for (int i = 0; i < m.Parameters.Count; i++)
                    if (AnalizaId.Ushort(m.Parameters[i].ParameterType) &&
                        (NazwyLatek.Contains(m.Parameters[i].Name) || (delegat && NazwyBezWielkosci().Contains(m.Parameters[i].Name ?? ""))))
                        a.Polacz(AnalizaId.Param(m, i), AnalizaId.Korzen);
            }
    }
}
