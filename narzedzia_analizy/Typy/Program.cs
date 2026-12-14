using System;
using System.IO;
using System.Linq;
using Mono.Cecil;

// Inwentaryzacja i (opcjonalnie) przeróbka numeru postaci w ruchu (CitizenInstance) w Assembly-CSharp.
// Użycie: Typy.exe <Assembly-CSharp.dll> <plik_wyniku> [<przerobiony.dll>]
internal static class Program
{
    private static int Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(args[0]));
        var modul = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver });
        // Wszystkie ldc.i4 z rozmiarami gry w DLL (np. TM:PE): Typy.exe <gra> <wynik> --stale <dll>
        if (args.Length >= 4 && args[2] == "--stale")
        {
            var md = ModuleDefinition.ReadModule(args[3], new ReaderParameters { AssemblyResolver = resolver });
            var szukane = new System.Collections.Generic.HashSet<int> { 36864, 73728, 49152, 32768, 16384, 262144, 524288 };
            foreach (var t in AnalizaId.Wszystkie(md.Types))
                foreach (var m in t.Methods.Where(x => x.HasBody))
                    foreach (var i in m.Body.Instructions)
                        if (i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 && szukane.Contains((int)i.Operand))
                            Console.WriteLine(i.Operand + "\t" + t.FullName + "::" + m.Name + "\t" + i.Previous?.OpCode.Code + " | " + i.Next?.OpCode.Code + " " + i.Next?.Next?.OpCode.Code);
            return 0;
        }
        // Test stałych rozmiarów znanego moda: Typy.exe <gra> <wynik.dll> --stale-modu <mod.dll>
        if (args.Length >= 4 && args[2] == "--stale-modu")
        {
            var md = ModuleDefinition.ReadModule(args[3], new ReaderParameters { AssemblyResolver = resolver });
            var raport = new System.Collections.Generic.List<string>();
            var f = typeof(PrzerobkaModu).GetMethod("StaleZnanychModowBezMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Console.WriteLine("zmian: " + f.Invoke(null, new object[] { md, raport }));
            raport.ForEach(Console.WriteLine);
            int zostalo = AnalizaId.Wszystkie(md.Types).SelectMany(t => t.Methods.Where(x => x.HasBody)).SelectMany(m => m.Body.Instructions)
                .Count(i => i.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 && (int)i.Operand == 65536);
            Console.WriteLine("zostało ldc.i4 65536: " + zostalo);
            md.Write(args[1]);
            return 0;
        }
        // Test skryptu Adaptive Roads: Typy.exe <gra> <wynik.dll> --skrypt <skrypt.dll> <przerobiony AdaptiveRoads.dll>
        if (args.Length >= 5 && args[2] == "--skrypt")
        {
            var katalog = Path.GetDirectoryName(args[0]);
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                var n = new System.Reflection.AssemblyName(e.Name).Name;
                foreach (var d in new[] { katalog, Path.GetDirectoryName(args[4]), Path.GetDirectoryName(args[3]) })
                    if (File.Exists(Path.Combine(d, n + ".dll"))) return System.Reflection.Assembly.LoadFrom(Path.Combine(d, n + ".dll"));
                return null;
            };
            var cel = System.Reflection.Assembly.LoadFrom(args[4]);
            if (args.Length >= 6 && args[5] == "--pelny")
            {
                var ic = ModuleDefinition.ReadModule(Path.Combine(katalog, "ICities.dll"), new ReaderParameters { AssemblyResolver = resolver });
                var g = Obiekty.AnalizujGre(modul, ic);
                PrzerobkaModu.KluczeSkryptow = new System.Collections.Generic.HashSet<string>(g.SlotyId().Where(x => x != AnalizaId.Korzen));
                PrzerobkaModu.PodwojneSkryptow = new System.Collections.Generic.HashSet<string>(g.PodwojneUzyte);
                PrzerobkaModu.FolderGrySkryptow = katalog;
                PrzerobkaModu.NowaAnaliza = Obiekty.NowaAnaliza;
                PrzerobkaModu.NazwyLatek = Obiekty.NazwyParametrow(g, modul, ic);
                PrzerobkaModu.NazwyZwrotowLatek = Obiekty.NazwyZwrotow(g, modul, ic);
                PrzerobkaModu.TypyLatek = new System.Collections.Generic.HashSet<string>(Obiekty.Typy);
                PrzerobkaModu.FolderyModow.Add(Path.GetDirectoryName(args[4]));
            }
            var r = new System.Collections.Generic.List<string>();
            var wy = PrzerobkaModu.PrzerobSkrypt(File.ReadAllBytes(args[3]), cel, r);
            Console.WriteLine(wy == null ? "bez zmian" : "zmieniono: " + string.Join(", ", r.ToArray()));
            if (wy != null) File.WriteAllBytes(args[1], wy);
            return 0;
        }
        // Diagnostyka moda: Typy.exe <gra> <wynik> --mod-obiekty <folder_moda> <wzorzec miejsc>
        if (args.Length >= 5 && args[2] == "--mod-obiekty")
        {
            var ic = ModuleDefinition.ReadModule(Path.Combine(Path.GetDirectoryName(args[0]), "ICities.dll"), new ReaderParameters { AssemblyResolver = resolver });
            var g = Obiekty.AnalizujGre(modul, ic);
            var kl = new System.Collections.Generic.HashSet<string>(g.SlotyId().Where(x => x != AnalizaId.Korzen));
            PrzerobkaModu.NowaAnaliza = Obiekty.NowaAnaliza;
            PrzerobkaModu.FolderyModow.Add(Path.GetDirectoryName(args[3].TrimEnd('\\')));
            PrzerobkaModu.NazwyLatek = Obiekty.NazwyParametrow(g, modul, ic);
            PrzerobkaModu.NazwyZwrotowLatek = Obiekty.NazwyZwrotow(g, modul, ic);
            PrzerobkaModu.TypyLatek = new System.Collections.Generic.HashSet<string>(Obiekty.Typy);
            var pliki = Directory.GetFiles(args[3], "*.dll").Select(d => new System.Collections.Generic.KeyValuePair<string, byte[]>(d, File.ReadAllBytes(d))).ToList();
            var wyn = PrzerobkaModu.PrzerobWiele(pliki, args[3], Path.GetDirectoryName(args[0]), kl, new System.Collections.Generic.HashSet<string>());
            var wyjscie = Path.Combine(args[3], "_out"); Directory.CreateDirectory(wyjscie);
            foreach (var kv in wyn) if (kv.Value.Bajty != null) File.WriteAllBytes(Path.Combine(wyjscie, Path.GetFileName(kv.Key)), kv.Value.Bajty);
            foreach (var kv in wyn) Console.WriteLine(Path.GetFileName(kv.Key) + ": " + string.Join(" | ", kv.Value.Raport.ToArray()) + (kv.Value.Bledy.Count > 0 ? " !! " + string.Join(" ; ", kv.Value.Bledy.Take(5).ToArray()) : ""));
            var an = PrzerobkaModu.OstatniaAnaliza;
            foreach (var s in an.WszystkieSloty().Where(x => x.Contains(args[4])).OrderBy(x => x).Take(60))
                Console.WriteLine("  " + s + "  typ=" + an.TypSlotu(s) + "  ID=" + an.JestId(s) + "  klasa=" + an.Klasa(s));
            return 0;
        }
// Wszystkie mody w trybie obiektów: Typy.exe <gra> <wynik> --mody-obiekty <folder_workshop> <wyjście> (DLL-e + gra)
        if (args.Length >= 5 && args[2] == "--mody-obiekty")
        {
            var ic = ModuleDefinition.ReadModule(Path.Combine(Path.GetDirectoryName(args[0]), "ICities.dll"), new ReaderParameters { AssemblyResolver = resolver });
            var g = Obiekty.AnalizujGre(modul, ic);
            var kl = new System.Collections.Generic.HashSet<string>(g.SlotyId().Where(x => x != AnalizaId.Korzen));
            PrzerobkaModu.NowaAnaliza = Obiekty.NowaAnaliza;
            PrzerobkaModu.FolderyModow.Add(args[3]);
            PrzerobkaModu.NazwyLatek = Obiekty.NazwyParametrow(g, modul, ic);
            PrzerobkaModu.NazwyZwrotowLatek = Obiekty.NazwyZwrotow(g, modul, ic);
            PrzerobkaModu.TypyLatek = new System.Collections.Generic.HashSet<string>(Obiekty.Typy);
            System.Threading.Tasks.Parallel.ForEach(Directory.GetDirectories(args[3]), new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 1 }, folder =>
            {
                var pliki = Directory.GetFiles(folder, "*.dll").Select(d => new System.Collections.Generic.KeyValuePair<string, byte[]>(d, File.ReadAllBytes(d))).ToList();
                if (pliki.Count == 0) return;
                try
                {
                    var wyn = PrzerobkaModu.PrzerobWiele(pliki, folder, Path.GetDirectoryName(args[0]), kl, new System.Collections.Generic.HashSet<string>());
                    foreach (var kv in wyn)
                    {
                        var cel = Path.Combine(args[4], Path.GetFileName(folder)); Directory.CreateDirectory(cel);
                        if (kv.Value.Bajty != null) File.WriteAllBytes(Path.Combine(cel, Path.GetFileName(kv.Key)), kv.Value.Bajty);
                        foreach (var e in kv.Value.Bledy) Console.WriteLine(Path.GetFileName(folder) + "\\" + Path.GetFileName(kv.Key) + " ! " + e);
                    }
                }
                catch (Exception e) { Console.WriteLine("BŁĄD " + folder + ": " + e.Message); }
            });
            return 0;
        }
                // Test pamięci analizy: Typy.exe <gra> <plik_pamieci> --pamiec-test
        if (args.Length >= 3 && args[2] == "--pamiec-test")
        {
            Func<ModuleDefinition[]> wczytaj = () => new[] {
                ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate }),
                ModuleDefinition.ReadModule(Path.Combine(Path.GetDirectoryName(args[0]), "ICities.dll"), new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate }) };
            Func<ModuleDefinition[], AnalizaId, string> przerob = (m, an) =>
            {
                var p1 = new PrzerabiaczId(m[0], an); p1.Wykonaj();
                var rap = new System.Collections.Generic.List<string>(p1.Raport); var bl = new System.Collections.Generic.List<string>(p1.Bledy);
                SerializerId.Przerob(m[0], an, WbudowaneId.Utworz(m[0]), rap, bl);
                var p2 = new PrzerabiaczId(m[1], an); p2.Wykonaj();
                var sb = new System.Text.StringBuilder();
                foreach (var mm in m) using (var ms = new MemoryStream()) { mm.Write(ms); var b = ms.ToArray(); using (var md = System.Security.Cryptography.MD5.Create()) sb.Append(BitConverter.ToString(md.ComputeHash(b))).Append(' ').Append(b.Length).Append('\n'); }
                sb.Append("raport " + rap.Count + " bledy " + bl.Count);
                return sb.ToString();
            };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var A = wczytaj();
            var odA = PamiecAnalizy.Odcisk("test", A); long tOd = sw.ElapsedMilliseconds;
            var aA = Obiekty.AnalizujGre(A[0], A[1]); long tAn = sw.ElapsedMilliseconds - tOd;
            PamiecAnalizy.Zapisz(args[1], odA, aA, A); long tZap = sw.ElapsedMilliseconds - tOd - tAn;
            var wynA = przerob(A, aA);
            var B = wczytaj();
            sw.Restart();
            var odB = PamiecAnalizy.Odcisk("test", B); long tOdB = sw.ElapsedMilliseconds;
            var aB = args.Length >= 4 && args[3] == "--pelna" ? Obiekty.AnalizujGre(B[0], B[1]) : PamiecAnalizy.Wczytaj(args[1], odB, Obiekty.NowaAnaliza, B); long tWcz = sw.ElapsedMilliseconds - tOdB;
            if (aB == null) { Console.WriteLine("PAMIĘĆ NIE PASUJE (odciski " + (odA == odB ? "równe" : "różne") + ")"); return 1; }
            var wynB = przerob(B, aB);
            Console.WriteLine("odcisk " + tOd + " ms, analiza " + tAn + " ms, zapis " + tZap + " ms | odcisk2 " + tOdB + " ms, wczytanie " + tWcz + " ms, plik " + new FileInfo(args[1]).Length / 1024 + " KB");
            Console.WriteLine("PEŁNA:\n" + wynA + "\nZ PAMIĘCI:\n" + wynB);
            Console.WriteLine(wynA == wynB ? "WYNIK IDENTYCZNY" : "WYNIK RÓŻNY");
            return wynA == wynB ? 0 : 2;
        }
        // Tryb wszystkich obiektów: Typy.exe <gra> <wynik> --obiekty
        if (args.Length >= 3 && args[2] == "--obiekty")
        {
            var icities = ModuleDefinition.ReadModule(Path.Combine(Path.GetDirectoryName(args[0]), "ICities.dll"), new ReaderParameters { AssemblyResolver = resolver });
            var o = Obiekty.AnalizujGre(modul, icities);
            var s = o.SlotyId().Where(x => x != AnalizaId.Korzen).OrderBy(x => x).ToList();
            File.WriteAllLines(args[1], s.Select(x => x + "\t" + o.TypSlotu(x)).ToArray());
            Console.WriteLine("Miejsc z numerami obiektów: " + s.Count + " (" + string.Join(", ", s.GroupBy(x => x.Substring(0, 2)).Select(g => g.Key + g.Count()).ToArray()) + ")");
            var mostyO = o.Konflikty.Where(k => k.Contains("ID <->") || k.Contains("<-> ID")).ToList();
            File.WriteAllLines(Path.ChangeExtension(args[1], ".mosty.txt"), mostyO.ToArray());
            Console.WriteLine("Mostów do nie-ID: " + mostyO.Count);
            foreach (var g in mostyO.GroupBy(k => k.Split('|')[0].Trim() + " | " + k.Split('|')[2].Trim().Split('@')[0]).OrderByDescending(g => g.Count()).Take(45))
                Console.WriteLine("  " + g.Count() + "× " + g.Key.Substring(0, Math.Min(150, g.Key.Length)) + " | " + g.First().Split('|')[1].Trim());
            // Serializer: zapisy z numerem i odczyty trafiające do numeru (miejsca do zmiany formatu).
            var zap = o.Zapisy.Where(k => k.Value.Any(o.DoPoszerzenia)).Select(k => k.Key).ToList();
            var odc = o.Odczyty.Where(i => o.Konsumenci.TryGetValue(i, out var kk) && kk.Any(x => x == AnalizaId.Korzen || o.DoPoszerzenia(x))).ToList();
            Console.WriteLine("Serializer: zapisów numerów " + zap.Count + ", odczytów numerów " + odc.Count);
            foreach (var g in zap.Concat(odc).GroupBy(i => ((MethodReference)i.Operand).DeclaringType.Name + "." + ((MethodReference)i.Operand).Name).OrderByDescending(g => g.Count()))
                Console.WriteLine("  " + g.Count() + "× " + g.Key);
            // Przeróbka: Typy.exe <gra> <wynik> --obiekty <wyjście.dll> <LimityBezGranic.Patch.dll>
            if (args.Length >= 5)
            {
                var latka = System.Reflection.Assembly.LoadFrom(args[4]);
                var przer = new PrzerabiaczId(modul, o);
                przer.Wykonaj();
                var raport = new System.Collections.Generic.List<string>(przer.Raport);
                var bledy = new System.Collections.Generic.List<string>(przer.Bledy);
                SerializerId.Przerob(modul, o, WbudowaneId.Utworz(modul), raport, bledy);
                foreach (var r in raport) Console.WriteLine(r.Substring(0, Math.Min(300, r.Length)));
                Console.WriteLine("Do sprawdzenia: " + bledy.Count);
                foreach (var b in bledy.Distinct().Take(40)) Console.WriteLine("  ! " + b);
                var pi = new PrzerabiaczId(icities, o);
                pi.Wykonaj();
                foreach (var r in pi.Raport) Console.WriteLine("ICities: " + r.Substring(0, Math.Min(300, r.Length)));
                foreach (var b in pi.Bledy.Distinct().Take(20)) Console.WriteLine("  ICities ! " + b);
                modul.Write(args[3]);
                icities.Write(Path.Combine(Path.GetDirectoryName(args[3]), "ICities.dll"));
                Console.WriteLine("Zapisano: " + args[3] + " + ICities.dll");
            }
            return 0;
        }
        var a = Postacie.AnalizujGre(modul);

        var sloty = a.SlotyId().Where(s => s != AnalizaId.Korzen).OrderBy(s => s).ToList();
        File.WriteAllLines(args[1], sloty.Select(s => s + "\t" + a.TypSlotu(s)).ToArray());
        Console.WriteLine("Miejsc z numerem postaci: " + sloty.Count + ", podwójnych: " + a.PodwojneUzyte.Count);
        var mosty = a.Konflikty.Where(k => k.Contains("ID <->") || k.Contains("<-> ID")).ToList();
        Console.WriteLine("Mosty z numerem postaci: " + mosty.Count);
        foreach (var k in mosty.Take(10)) Console.WriteLine("  " + k);
        Console.WriteLine("Ostrzeżenia analizy: " + a.Ostrzezenia.Count);
        foreach (var w in a.Ostrzezenia.Take(10)) Console.WriteLine("  " + w);

        // Tryb skanowania modów: Typy.exe <gra> <wynik> --mody <folder_workshop>
        if (args.Length >= 4 && args[2] == "--mody")
        {
            var klucze = new System.Collections.Generic.HashSet<string>(sloty.Concat(a.PodwojneUzyte));
            foreach (var dll in Directory.GetFiles(args[3], "*.dll", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(dll).StartsWith("0Harmony") || Path.GetFileName(dll).StartsWith("CitiesHarmony") || Path.GetFileName(dll).StartsWith("Mono.") || Path.GetFileName(dll).StartsWith("System.")) continue;
                ModuleDefinition mm;
                try { mm = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver }); } catch { continue; }
                var trafienia = new System.Collections.Generic.SortedSet<string>();
                foreach (var t in AnalizaId.Wszystkie(mm.Types))
                {
                    foreach (var m in t.Methods.Where(x => x.HasBody))
                        foreach (var i in m.Body.Instructions)
                        {
                            if (i.Operand is FieldReference fr && !(fr is FieldDefinition) && (klucze.Contains(AnalizaId.Pole(fr)) || klucze.Contains(AnalizaId.Element(AnalizaId.Pole(fr))) || a.NaszeArray16(fr.FieldType) || a.NaszeArray16(fr.DeclaringType)))
                                trafienia.Add("pole " + fr.DeclaringType.Name + "." + fr.Name);
                            if (i.Operand is MethodReference mr && !(mr is MethodDefinition) && (Enumerable.Range(0, mr.Parameters.Count).Any(k => klucze.Contains(AnalizaId.Param(mr, k))) || klucze.Contains(AnalizaId.Zwrot(mr)) || a.NaszeArray16(mr.DeclaringType)))
                                trafienia.Add("metoda " + mr.DeclaringType.Name + "." + mr.Name);
                        }
                    // Nadpisania metod gry (np. własne AI postaci).
                    foreach (var m in t.Methods.Where(x => x.IsVirtual))
                    {
                        MethodReference b = null;
                        try { b = AnalizaId.Bazowa(m); } catch { }
                        if (b != null && Enumerable.Range(0, b.Parameters.Count).Any(k => klucze.Contains(AnalizaId.Param(b, k)))) trafienia.Add("nadpisanie " + b.DeclaringType.Name + "." + b.Name);
                    }
                    // Łatki Harmony z parametrem „ref CitizenInstance” i ushort (sygnatura oryginału).
                    foreach (var m in t.Methods)
                        if (m.Parameters.Any(p => p.ParameterType.Name.StartsWith("CitizenInstance")) && m.Parameters.Any(p => AnalizaId.Ushort(p.ParameterType)) && !m.IsVirtual)
                            trafienia.Add("łatka? " + t.Name + "." + m.Name);
                }
                if (trafienia.Count > 0) Console.WriteLine(Path.GetFileName(Path.GetDirectoryName(dll)) + "\\" + Path.GetFileName(dll) + ": " + trafienia.Count + "  " + string.Join("; ", trafienia.Take(6).ToArray()));
            }
            return 0;
        }
        // Tryb przeróbki modów: Typy.exe <gra> <wynik> --przerob-mody <folder_workshop> <folder_wyjścia>
        if (args.Length >= 5 && args[2] == "--przerob-mody")
        {
            var podwojne = new System.Collections.Generic.HashSet<string>(a.PodwojneUzyte);
            var klucze = new System.Collections.Generic.HashSet<string>(a.SlotyId().Where(s => s != AnalizaId.Korzen));
            Directory.CreateDirectory(args[4]);
            PrzerobkaModu.FolderyModow.Add(args[3]);
            foreach (var folder in Directory.GetDirectories(args[3]))
            {
                var dlle = Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories)
                    .Where(d => { var n = Path.GetFileName(d); return !(n.StartsWith("0Harmony") || n.StartsWith("CitiesHarmony") || n.StartsWith("Mono.") || n.StartsWith("System.")); })
                    .Select(d => new System.Collections.Generic.KeyValuePair<string, byte[]>(d, File.ReadAllBytes(d))).ToList();
                if (dlle.Count == 0) continue;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                System.Collections.Generic.Dictionary<string, PrzerobkaModu.Wynik> wyniki;
                try { wyniki = PrzerobkaModu.PrzerobWiele(dlle, folder, Path.GetDirectoryName(args[0]), klucze, podwojne); }
                catch (Exception e) { Console.WriteLine("BŁĄD " + folder + ": " + e.Message); continue; }
                foreach (var kv in wyniki)
                {
                    var w = kv.Value;
                    if (w.Bajty == null && w.Bledy.Count == 0) continue;
                    string id = Path.GetFileName(folder), nazwa = Path.GetFileName(kv.Key);
                    var cel = Path.Combine(args[4], id);
                    Directory.CreateDirectory(cel);
                    if (w.Bajty != null) File.WriteAllBytes(Path.Combine(cel, nazwa), w.Bajty);
                    Console.WriteLine(id + "\\" + nazwa + " (" + sw.ElapsedMilliseconds + " ms): " + string.Join(" | ", w.Raport.ToArray()));
                    foreach (var b in w.Bledy.Distinct()) Console.WriteLine("   ! " + b);
                }
            }
            return 0;
        }
        if (args.Length < 3) return 0;
        var p = new PrzerabiaczId(modul, a);
        p.Wykonaj();
        Postacie.Stale(p);
        foreach (var r in p.Raport) Console.WriteLine(r);
        Console.WriteLine("Do sprawdzenia: " + p.Bledy.Count);
        foreach (var b in p.Bledy.Distinct().Take(40)) Console.WriteLine("  ! " + b);
        modul.Write(args[2]);
        Console.WriteLine("Zapisano: " + args[2]);
        return 0;
    }
}

