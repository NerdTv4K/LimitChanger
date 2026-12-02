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
        foreach (var p in pliki)
        {
            wyniki[p.Key] = new Wynik();
            try
            {
                // Strumień zostaje otwarty; tryb Immediate wczytuje wszystko od razu.
                var mod = ModuleDefinition.ReadModule(new MemoryStream(p.Value), new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate });
                // Mod bez odwołań do Assembly-CSharp i ICities nie wymaga przeróbki.
                if (mod.AssemblyReferences.Any(r => r.Name == "Assembly-CSharp" || r.Name == "ICities")) moduly.Add(new KeyValuePair<string, ModuleDefinition>(p.Key, mod));
            }
            catch (Exception e) { wyniki[p.Key].Bledy.Add("Odczyt: " + e.Message); }
        }
        if (moduly.Count == 0) return wyniki;

        var a = NowaAnaliza();
        foreach (var k in kluczeGry) a.Polacz(k, AnalizaId.Korzen);
        a.PodwojneUzyte.UnionWith(podwojneGry);
        foreach (var kv in moduly) ZiarnaLatek(a, kv.Value);
        // Składowe gry (Assembly-CSharp, ICities…) z ushort, których gra NIE poszerzyła (np. PropManager.CreateProp – numer
        // propa): osobny korzeń, żeby mod łączący różne numery w jednej zmiennej nie zmienił ich sygnatur.
        a.Korzenie.Add("OBCE");
        foreach (var kv in moduly) ObceNieId(a, kv.Value, kluczeGry);
        OstatniaAnaliza = a;
        for (int przebieg = 0; przebieg < 2; przebieg++)
            foreach (var kv in moduly) a.Analizuj(kv.Value);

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
                if (prz.Zmian + refl + kody + stale + rzut > 0) zmienione.Add(kv.Value);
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

    // Intersection Marking Tool 1.15: transpiler LoadCustomContent ma na sztywno numery zmiennych z gry 1.21.1
    // (GameObject 47, NetInfo 54, bool 55). W 1.21.2 przesunęły się – podstawiamy numery wyliczone z bieżącej gry
    // (ostatni GameObject przed NetInfo, NetInfo, pierwszy bool po NetInfo). Gdy gra ma stare numery – nic nie zmieniamy.
    internal static string FolderGry;
    private static int StaleImt(ModuleDefinition mod, List<string> raport)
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

    public static int StaleZnanychModow(ModuleDefinition mod, List<string> raport)
    {
        if (mod.Assembly?.Name.Name == "ImprovedPublicTransport2") return StaleIpt2(mod, raport);
        if (mod.Assembly?.Name.Name == "IntersectionMarkingTool") return StaleImt(mod, raport);
        if (mod.Assembly?.Name.Name != "TrafficManager") return 0;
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

    // Łatki Harmony: parametry ushort nazwane jak numer postaci w grze (Harmony wiąże je po nazwie z oryginałem).
    private static void ZiarnaLatek(AnalizaId a, ModuleDefinition mod)
    {
        foreach (var t in AnalizaId.Wszystkie(mod.Types))
            foreach (var m in t.Methods)
            {
                // Delegaty też: mody wiążą je przez refleksję z metodami gry (AccessTools.MethodDelegate, Delegate.CreateDelegate –
                // np. TM:PE FindParkingSpaceRoadSideDelegate(ushort ignoreParked…)); typy parametrów muszą się zgadzać z poszerzoną grą.
                bool delegat = (m.Name == "Invoke" || m.Name == "BeginInvoke") && t.BaseType?.FullName == "System.MulticastDelegate";
                bool latka = delegat || m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer" ||
                             m.CustomAttributes.Any(c => c.AttributeType.Name.StartsWith("Harmony")) ||
                             m.Parameters.Any(p => TypyLatek.Contains(p.ParameterType.GetElementType().Name));
                if (!latka) continue;
                for (int i = 0; i < m.Parameters.Count; i++)
                    if (AnalizaId.Ushort(m.Parameters[i].ParameterType) &&
                        (NazwyLatek.Contains(m.Parameters[i].Name) || (delegat && NazwyBezWielkosci().Contains(m.Parameters[i].Name ?? ""))))
                        a.Polacz(AnalizaId.Param(m, i), AnalizaId.Korzen);
            }
    }
}
