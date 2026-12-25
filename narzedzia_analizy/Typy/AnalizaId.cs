using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Analiza przepływu danych: które „miejsca” (pola, parametry, zmienne, wartości zwracane, elementy tablic)
// przechowują numer danego rodzaju obiektu (np. postaci w ruchu). Miejsca łączone są w klasy (union-find),
// gdy wartość przepływa z jednego do drugiego lub gdy dwie wartości są porównywane.
// Dodatkowo zapamiętuje instrukcje, które trzeba będzie zmienić przy poszerzaniu typu (rzutowania, dostępy do tablic…).
public sealed class AnalizaId
{
    public const string Korzen = "ID";

    private readonly Dictionary<string, string> rodzic = new Dictionary<string, string>();
    private readonly Dictionary<string, string> typSlotu = new Dictionary<string, string>();
    public readonly List<string> Ostrzezenia = new List<string>();

    // Typ elementu, którego Array16<T> oznacza nasze ID (np. "CitizenInstance").
    public readonly string TypElementu;
    // Typy elementów kontenerów Array16<T>, których numery poszerzamy (np. CitizenInstance, Building, NetSegment…).
    public readonly HashSet<string> TypyElementow;

    public AnalizaId(params string[] typyElementow)
    {
        TypElementu = typyElementow[0];
        TypyElementow = new HashSet<string>(typyElementow);
    }

    // Odtworzenie z pamięci (PamiecAnalizy): wszystkie podane miejsca należą do klasy numerów (korzeń).
    internal void OdtworzId(IEnumerable<string> slotyId)
    {
        rodzic[Korzen] = Korzen;
        foreach (var s in slotyId) rodzic[s] = Korzen;
    }

    // ---------- union-find ----------
    public string Znajdz(string s)
    {
        if (!rodzic.TryGetValue(s, out var r)) { rodzic[s] = s; return s; }
        if (r == s) return s;
        var k = Znajdz(r);
        rodzic[s] = k;
        return k;
    }

    // Korzenie innych rodzajów numerów (budynek, pojazd, węzeł…). Połączenie dwóch różnych korzeni to „most” –
    // nie łączymy, tylko zapisujemy konflikt z miejscem w kodzie.
    public readonly HashSet<string> Korzenie = new HashSet<string> { Korzen };
    public readonly List<string> Konflikty = new List<string>();
    public string Kontekst = "";

    // Miejsca „podwójne”: raz trzymają nasz numer, raz numer innego rodzaju. Dostają szerszy typ, ale nie łączą klas.
    // Wzorzec może mieć jedną gwiazdkę: "prefiks*sufiks".
    public readonly HashSet<string> Podwojne = new HashSet<string>();
    public readonly HashSet<string> PodwojneUzyte = new HashSet<string>();

    public bool JestPodwojne(string s)
    {
        if (Podwojne.Contains(s)) return true;
        foreach (var p in Podwojne)
        {
            int gw = p.IndexOf('*');
            if (gw < 0) continue;
            string pre = p.Substring(0, gw), suf = p.Substring(gw + 1);
            if (s.StartsWith(pre) && s.EndsWith(suf)) return true;
        }
        return false;
    }

    public void Polacz(string a, string b)
    {
        if (a == null || b == null) return;
        if (JestPodwojne(a) || JestPodwojne(b))
        {
            if (JestId(a) || a == Korzen) PodwojneUzyte.Add(b);
            if (JestId(b) || b == Korzen) PodwojneUzyte.Add(a);
            return;
        }
        // Ta sama tablica w dwóch miejscach (np. pole i zmienna lokalna) → ich elementy też są tym samym miejscem.
        if ((JestTablica(a) && JestTablica(b)) || (JestTablicaKolekcji(a) && JestTablicaKolekcji(b))) Polacz(Element(a), Element(b));
        var ra = Znajdz(a); var rb = Znajdz(b);
        if (ra == rb) return;
        bool ka = Korzenie.Contains(ra), kb = Korzenie.Contains(rb);
        if (ka && kb)
        {
            if (Konflikty.Count < 5000) Konflikty.Add(ra + " <-> " + rb + " | " + a + " = " + b + " | " + Kontekst);
            return;
        }
        // Ta sama kolekcja w dwóch miejscach → jej elementy też. Reprezentant kolekcji na klasę: niezależnie od kolejności
        // łączenia i nadawania typów elementy wszystkich kolekcji jednej klasy są wspólne.
        repKol.TryGetValue(ra, out var reprA); repKol.TryGetValue(rb, out var reprB);
        if (reprA == null && JestKolekcja(a)) reprA = a;
        if (reprB == null && JestKolekcja(b)) reprB = b;
        if (kb) rodzic[ra] = rb; else rodzic[rb] = ra;
        repKol.Remove(ra); repKol.Remove(rb);
        var nowy = kb ? rb : ra;
        if (reprA != null) repKol[nowy] = reprA; else if (reprB != null) repKol[nowy] = reprB;
        if (reprA != null && reprB != null && reprA != reprB) PolaczElementy(reprA, reprB);
    }

    private readonly Dictionary<string, string> repKol = new Dictionary<string, string>();

    private void PolaczElementy(string a, string b)
    {
        if (Glebokosc(a) >= 4 || Glebokosc(b) >= 4) return;
        for (int p = 0; p < 3; p++)
        {
            string ea = EK(a, p), eb = EK(b, p);
            if (typSlotu.ContainsKey(ea) && !typSlotu.ContainsKey(eb)) { typSlotu[eb] = typSlotu[ea]; if (typyKol.TryGetValue(ea, out var te)) typyKol[eb] = te; }
            else if (typSlotu.ContainsKey(eb) && !typSlotu.ContainsKey(ea)) { typSlotu[ea] = typSlotu[eb]; if (typyKol.TryGetValue(eb, out var te)) typyKol[ea] = te; }
            if (p < 2 || typSlotu.ContainsKey(ea)) Polacz(ea, eb);
        }
    }

    // Miejsce dostało typ kolekcji, będąc już w klasie: łączymy jego elementy z reprezentantem klasy.
    private void NowaKolekcja(string s)
    {
        if (!rodzic.ContainsKey(s)) return;
        var r = Znajdz(s);
        if (repKol.TryGetValue(r, out var k)) { if (k != s) PolaczElementy(s, k); }
        else repKol[r] = s;
    }

    public bool JestId(string slot) => slot != null && rodzic.ContainsKey(slot) && Znajdz(slot) == Znajdz(Korzen);

    // Miejsca do poszerzenia: klasa naszego numeru + miejsca podwójne, do których trafia nasz numer.
    public bool DoPoszerzenia(string slot) => slot != null && slot != Korzen && (JestId(slot) || PodwojneUzyte.Contains(slot));

    public IEnumerable<string> SlotyId() => rodzic.Keys.ToList().Where(JestId).ToList();

    public IEnumerable<string> WszystkieSloty() => rodzic.Keys.ToList();
    public string Klasa(string s) => rodzic.ContainsKey(s) ? Znajdz(s) : "-";

    public string TypSlotu(string s) => typSlotu.TryGetValue(s, out var t) ? t : "?";

    private bool JestTablica(string s) => typSlotu.TryGetValue(s, out var t) && t.Contains("[]") && !t.Contains("element");

    // ---------- zapamiętane instrukcje ----------
    // Rzutowanie/newarr → miejsca, do których trafia jego wynik.
    public readonly Dictionary<Instruction, HashSet<string>> Konsumenci = new Dictionary<Instruction, HashSet<string>>();
    // ldelem/stelem/ldelema → miejsca-tablice, na których działa.
    public readonly Dictionary<Instruction, HashSet<string>> Tablice = new Dictionary<Instruction, HashSet<string>>();
    // ldind/stind/ldobj/stobj → miejsca, których adres jest użyty.
    public readonly Dictionary<Instruction, HashSet<string>> Adresy = new Dictionary<Instruction, HashSet<string>>();
    // Metody, których adres jest brany (ldftn) – zmiana ich sygnatury zepsułaby delegaty.
    public readonly List<KeyValuePair<MethodDefinition, Instruction>> Delegaty = new List<KeyValuePair<MethodDefinition, Instruction>>();
    // Serializer: wywołania zapisu → sloty zapisywanej wartości; odczyty (konsumenci w Konsumenci).
    public readonly Dictionary<Instruction, HashSet<string>> Zapisy = new Dictionary<Instruction, HashSet<string>>();
    public readonly HashSet<Instruction> Odczyty = new HashSet<Instruction>();
    // Rzutowania (conv.u2) zasilające zapisywaną wartość – do usunięcia, gdy zapis staje się 24-bitowy.
    public readonly Dictionary<Instruction, HashSet<Instruction>> ZrodlaZapisow = new Dictionary<Instruction, HashSet<Instruction>>();

    public static bool JestSerializerem(TypeReference t)
    {
        string n = t.FullName;
        return n.StartsWith("ColossalFramework.IO.EncodedArray") || n == "ColossalFramework.IO.DataSerializer";
    }

    // Wywołania kolekcji generycznych z ushort: (miejsce w kodzie, sloty argumentu).
    public readonly List<KeyValuePair<string, HashSet<string>>> GenerykiUshort = new List<KeyValuePair<string, HashSet<string>>>();

    private static void Dopisz(Dictionary<Instruction, HashSet<string>> d, Instruction i, IEnumerable<string> s)
    {
        if (!d.TryGetValue(i, out var z)) d[i] = z = new HashSet<string>();
        foreach (var x in s) z.Add(x);
    }

    // ---------- nazwy miejsc ----------
    // Typ deklarujący bez argumentów generycznych: odwołanie przez instancję (Klasa`1<X>::Metoda) i definicja (Klasa`1::Metoda)
    // to to samo miejsce.
    private static string TypKlucza(TypeReference t) => t is GenericInstanceType g ? g.ElementType.FullName : t.FullName;
    public static string Pole(FieldReference f) => "F:" + TypKlucza(f.DeclaringType) + "::" + f.Name;
    public static string Param(MethodReference m, int i) => "P:" + Klucz(m) + "#" + i;
    public static string Zmienna(MethodDefinition m, int i) => "L:" + Klucz(m) + "#" + i;
    public static string Zwrot(MethodReference m) => "R:" + Klucz(m);
    public static string Element(string tablica) => "E:" + tablica;
    public static string Klucz(MethodReference m) =>
        TypKlucza(m.DeclaringType) + "::" + m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName).ToArray()) + ")";

    public static bool Ushort(TypeReference t)
    {
        if (t == null) return false;
        if (t is ByReferenceType br) t = br.ElementType;
        return t.MetadataType == MetadataType.UInt16;
    }

    public static bool UshortTab(TypeReference t)
    {
        if (t is ByReferenceType br) t = br.ElementType;
        return t is ArrayType a && a.ElementType.MetadataType == MetadataType.UInt16;
    }

    private void Zanotuj(string slot, string typ) { if (slot != null && !typSlotu.ContainsKey(slot)) typSlotu[slot] = typ; }

    // ---------- analiza modułu ----------
    public void Analizuj(ModuleDefinition modul)
    {
        var metody = Wszystkie(modul.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
        PolaczNadpisania(modul);
        foreach (var m in metody)
        {
            try { AnalizujMetode(m); }
            catch (Exception e) { Ostrzezenia.Add("Analiza " + Klucz(m) + ": " + e.Message); }
        }
    }

    // Metody, które muszą mieć te same typy: nadpisania klas, jawne nadpisania (.override), implementacje interfejsów
    // (także z innych modułów i generycznych). Łączenie po kluczach – działa między modułami analizowanymi wspólnie.
    private void PolaczNadpisania(ModuleDefinition modul)
    {
        foreach (var t in Wszystkie(modul.Types))
        {
            foreach (var m in t.Methods.Where(x => x.IsVirtual))
            {
                var baza = Bazowa(m);
                if (baza != null) PolaczSygnatury(m, baza);
                foreach (var o in m.Overrides) PolaczSygnatury(m, o);
            }
            if (!t.HasInterfaces) continue;
            var ti = SlotInterfejsow(t);
            foreach (var ii in t.Interfaces)
            {
                TypeDefinition iface;
                try { iface = ii.InterfaceType.Resolve(); } catch { continue; }
                if (iface == null) continue;
                foreach (var im in iface.Methods)
                {
                    var impl = Implementacja(t, im);
                    if (impl == null) continue;
                    PolaczSygnatury(impl, im);
                    // Interfejs generyczny z ushort (IEnumerator<ushort>.get_Current → T): implementacja = element TI:<typ>.
                    if (ti == null || !(ii.InterfaceType is GenericInstanceType ig) || !Kolekcja(ig)) continue;
                    if (im.ReturnType is GenericParameter rg && Sledzony(impl.ReturnType)) { ZanotujTyp(Zwrot(impl), impl.ReturnType); Polacz(Zwrot(impl), EK(ti, rg.Position)); }
                    // Zwrot z T w środku (IEnumerable<T>.GetEnumerator → IEnumerator<T>): element j zwrotu = element T typu.
                    else if (im.ReturnType is GenericInstanceType rgi && Kolekcja(impl.ReturnType))
                    {
                        ZanotujTyp(Zwrot(impl), impl.ReturnType);
                        for (int j = 0; j < rgi.GenericArguments.Count; j++)
                            if (rgi.GenericArguments[j] is GenericParameter jg) Polacz(EK(Zwrot(impl), j), EK(ti, jg.Position));
                    }
                    for (int k = 0; k < im.Parameters.Count && k < impl.Parameters.Count; k++)
                        if (im.Parameters[k].ParameterType is GenericParameter pg && Sledzony(impl.Parameters[k].ParameterType))
                        { ZanotujTyp(Param(impl, k), impl.Parameters[k].ParameterType); Polacz(Param(impl, k), EK(ti, pg.Position)); }
                }
            }
        }
    }

    private void PolaczSygnatury(MethodReference a1, MethodReference b1)
    {
        int n = Math.Min(a1.Parameters.Count, b1.Parameters.Count);
        for (int i = 0; i < n; i++)
        {
            TypeReference ta = a1.Parameters[i].ParameterType, tb = b1.Parameters[i].ParameterType;
            if (!Sledzony(ta) && !Sledzony(tb)) continue;
            // Typy obu stron (kolekcje: potrzebne do łączenia ich elementów).
            if (Sledzony(ta)) ZanotujTyp(Param(a1, i), ta);
            if (Sledzony(tb)) ZanotujTyp(Param(b1, i), tb);
            Polacz(Param(a1, i), Param(b1, i));
        }
        if (Sledzony(a1.ReturnType) || Sledzony(b1.ReturnType))
        {
            if (Sledzony(a1.ReturnType)) ZanotujTyp(Zwrot(a1), a1.ReturnType);
            if (Sledzony(b1.ReturnType)) ZanotujTyp(Zwrot(b1), b1.ReturnType);
            Polacz(Zwrot(a1), Zwrot(b1));
        }
    }

    // Implementacja metody interfejsu w typie (lub jego bazach): jawna (.override) albo po nazwie i parametrach
    // (parametr generyczny interfejsu pasuje do dowolnego typu).
    public static MethodDefinition Implementacja(TypeDefinition t, MethodDefinition im)
    {
        for (var typ = t; typ != null;)
        {
            foreach (var m in typ.Methods)
                if (m.Overrides.Any(o => o.Name == im.Name && o.Parameters.Count == im.Parameters.Count && o.DeclaringType.Name == im.DeclaringType.Name)) return m;
            foreach (var m in typ.Methods)
                if (m.IsVirtual && m.Name == im.Name && m.Parameters.Count == im.Parameters.Count &&
                    Enumerable.Range(0, m.Parameters.Count).All(i => ZgodnyTyp(m.Parameters[i].ParameterType, im.Parameters[i].ParameterType)))
                    return m;
            TypeDefinition b = null;
            try { b = typ.BaseType?.Resolve(); } catch { }
            typ = b;
        }
        return null;
    }

    private static bool ZgodnyTyp(TypeReference impl, TypeReference wzor)
    {
        if (wzor.ContainsGenericParameter) return true;
        string a1 = impl.FullName, b1 = wzor.FullName;
        if (a1 == b1) return true;
        // ushort vs uint (jedna strona już poszerzona w innym przebiegu) też pasuje.
        return a1.Replace("System.UInt32", "System.UInt16") == b1.Replace("System.UInt32", "System.UInt16");
    }

    public static MethodReference Bazowa(MethodDefinition m)
    {
        if (!m.IsVirtual || m.IsNewSlot) return null;
        var typ = m.DeclaringType.BaseType;
        while (typ != null)
        {
            TypeDefinition def;
            try { def = typ.Resolve(); } catch { return null; }
            if (def == null) return null;
            foreach (var b in def.Methods)
                if (b.Name == m.Name && b.IsVirtual && b.Parameters.Count == m.Parameters.Count &&
                    b.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(m.Parameters.Select(p => p.ParameterType.FullName)))
                    return b;
            typ = def.BaseType;
        }
        return null;
    }

    // Wartość na stosie: z jakich miejsc pochodzi i jakie instrukcje (rzutowania, newarr) ją wyprodukowały.
    private sealed class Wartosc
    {
        public readonly HashSet<string> Sloty = new HashSet<string>();
        public readonly HashSet<Instruction> Zrodla = new HashSet<Instruction>();
        public Wartosc Kopia() { var w = new Wartosc(); w.Sloty.UnionWith(Sloty); w.Zrodla.UnionWith(Zrodla); return w; }
        public bool Dolacz(Wartosc o)
        {
            if (o == null) return false;
            int n = Sloty.Count + Zrodla.Count;
            Sloty.UnionWith(o.Sloty); Zrodla.UnionWith(o.Zrodla);
            return Sloty.Count + Zrodla.Count != n;
        }
    }

    private sealed class Stos
    {
        public readonly List<Wartosc> W = new List<Wartosc>();
        public Stos Kopia() { var s = new Stos(); foreach (var x in W) s.W.Add(x.Kopia()); return s; }
    }

    private void AnalizujMetode(MethodDefinition m)
    {
        var ins = m.Body.Instructions;
        var stany = new Dictionary<Instruction, Stos>();
        var kolejka = new Queue<Instruction>();
        void Dodaj(Instruction i, Stos s)
        {
            if (i == null) return;
            if (!stany.TryGetValue(i, out var stary)) { stany[i] = s.Kopia(); kolejka.Enqueue(i); return; }
            bool zmiana = false;
            int n = Math.Min(stary.W.Count, s.W.Count);
            for (int k = 0; k < n; k++) if (stary.W[k].Dolacz(s.W[k])) zmiana = true;
            if (zmiana) kolejka.Enqueue(i);
        }
        Dodaj(ins[0], new Stos());
        foreach (var h in m.Body.ExceptionHandlers)
        {
            var s = new Stos();
            if (h.HandlerType == ExceptionHandlerType.Catch || h.HandlerType == ExceptionHandlerType.Filter) s.W.Add(new Wartosc());
            Dodaj(h.HandlerStart, s);
            if (h.FilterStart != null) Dodaj(h.FilterStart, s);
        }
        int limit = ins.Count * 30;
        while (kolejka.Count > 0 && limit-- > 0)
        {
            var i = kolejka.Dequeue();
            var s = stany[i].Kopia();
            Kontekst = Klucz(m) + " @IL_" + i.Offset.ToString("X4") + " " + i.OpCode.Code + (i.Operand is MemberReference mref ? " " + mref.Name : "");
            Krok(m, i, s);
            if (Pushed != null && s.W.Count > 0 && s.W[s.W.Count - 1].Sloty.Count > 0 && Kladzione(i) > 0) Dopisz(Pushed, i, s.W[s.W.Count - 1].Sloty);
            var fc = i.OpCode.FlowControl;
            if (i.OpCode.Code == Code.Leave || i.OpCode.Code == Code.Leave_S) Dodaj((Instruction)i.Operand, new Stos());
            else if (fc == FlowControl.Branch) Dodaj((Instruction)i.Operand, s);
            else if (fc == FlowControl.Cond_Branch)
            {
                if (i.Operand is Instruction cel) Dodaj(cel, s);
                else if (i.Operand is Instruction[] cele) foreach (var c in cele) Dodaj(c, s);
                Dodaj(i.Next, s);
            }
            else if (fc != FlowControl.Return && fc != FlowControl.Throw) Dodaj(i.Next, s);
        }
        if (limit <= 0) Ostrzezenia.Add("Limit iteracji w " + Klucz(m));
    }

    private static Wartosc Zdejmij(Stos s)
    {
        if (s.W.Count == 0) return new Wartosc();
        var v = s.W[s.W.Count - 1];
        s.W.RemoveAt(s.W.Count - 1);
        return v;
    }

    private static Wartosc Ze(string slot) { var w = new Wartosc(); if (slot != null) w.Sloty.Add(slot); return w; }

    // Przepływ wartości do miejsca: łączy klasy i zapisuje konsumenta dla rzutowań/newarr, z których wartość pochodzi.
    private void Wlej(Wartosc w, string cel)
    {
        if (cel == null) return;
        foreach (var x in w.Sloty) Polacz(x, cel);
        foreach (var z in w.Zrodla) Dopisz(Konsumenci, z, new[] { cel });
    }

    // Typy, których miejsca śledzimy: ushort, ushort[], kolekcje generyczne z ushort (FastList<ushort>, HashSet<ushort>,
    // Dictionary<ushort,…>, ich enumeratory, KeyValuePair) i tablice takich kolekcji.
    public static bool Sledzony(TypeReference t) => Ushort(t) || UshortTab(t) || Kolekcja(t) || TablicaKolekcji(t);

    public static bool Kolekcja(TypeReference t)
    {
        if (t is ByReferenceType br) t = br.ElementType;
        return t is GenericInstanceType g && g.ElementType.Name != "Array16`1" && g.GenericArguments.Any(x => x.MetadataType == MetadataType.UInt16 || Kolekcja(x) || TablicaKolekcji(x) || (x is ArrayType xa && xa.ElementType.MetadataType == MetadataType.UInt16));
    }

    public static bool TablicaKolekcji(TypeReference t)
    {
        if (t is ByReferenceType br) t = br.ElementType;
        return t is ArrayType a && Kolekcja(a.ElementType);
    }

    // Element kolekcji na pozycji argumentu generycznego p (np. FastList<ushort> → p=0; Dictionary<K,V> → 0 lub 1).
    public static string ElementKolekcji(string kolekcja, int p) => "C:" + kolekcja + "#" + p;

    // Typy kolekcji (do typów ich elementów – element może sam być kolekcją, np. List<ValueTuple<X,ushort>>).
    private readonly Dictionary<string, GenericInstanceType> typyKol = new Dictionary<string, GenericInstanceType>();
    private static int Glebokosc(string s) { int n = 0; for (int k = 0; k + 1 < s.Length; k++) if (s[k] == 'C' && s[k + 1] == ':') n++; return n; }

    // Element kolekcji c na pozycji p z zapamiętanym typem (jeśli znamy typ kolekcji).
    private string EK(string c, int p)
    {
        var e = ElementKolekcji(c, p);
        if (!typSlotu.ContainsKey(e) && typyKol.TryGetValue(c, out var g) && p < g.GenericArguments.Count) ZanotujTyp(e, g.GenericArguments[p]);
        return e;
    }

    // Słownik widziany jako lista par (IEnumerable<KeyValuePair<K,V>>: foreach po IDictionary, LINQ): element tej listy to para
    // o kluczu i wartości słownika – nie klucz. Bez tego klucz zostawał ushort i foreach wołał interfejs, którego słownik
    // <uint,…> nie ma (TM:PE: światła czasowe → gra się zamykała).
    private string JakoPary(string c)
    {
        if (!typyKol.TryGetValue(c, out var g) || g.GenericArguments.Count != 2 || g.ElementType.Name.StartsWith("KeyValuePair`") || g.ElementType.Name.StartsWith("ValueTuple`") || !g.ElementType.Name.Contains("Dictionary`")) return c;
        TypeReference para = null, lista = null;
        TypeDefinition d = null;
        try { d = g.ElementType.Resolve(); } catch { }
        var wz = d?.Interfaces.Select(x => x.InterfaceType).OfType<GenericInstanceType>().FirstOrDefault(x => x.ElementType.Name == "IEnumerable`1" && x.GenericArguments[0] is GenericInstanceType);
        if (wz != null) { lista = Inst(wz, null, g.GenericArguments); para = ((GenericInstanceType)lista).GenericArguments[0]; }
        if (para == null) return c;
        var s = "KVL:" + c;
        ZanotujTyp(s, lista);
        for (int p = 0; p < 2; p++) Polacz(EK(EK(s, 0), p), EK(c, p));
        return s;
    }

    public static TypeReference Inst(TypeReference t, IList<TypeReference> margs, IList<TypeReference> targs)
    {
        if (t is GenericParameter gp)
        {
            var l = gp.Type == GenericParameterType.Method ? margs : targs;
            return l != null && gp.Position < l.Count ? l[gp.Position] : t;
        }
        if (t is ByReferenceType br) return new ByReferenceType(Inst(br.ElementType, margs, targs));
        if (t is ArrayType at) return new ArrayType(Inst(at.ElementType, margs, targs), at.Rank);
        if (t is GenericInstanceType g)
        {
            var n = new GenericInstanceType(g.ElementType);
            foreach (var x in g.GenericArguments) n.GenericArguments.Add(Inst(x, margs, targs));
            return n;
        }
        return t;
    }

    // Miejsce obiektów typu (z tego lub innego modułu), który implementuje interfejs generyczny z ushort – null, jeśli żaden.
    public static string NazwaSlotuInterfejsow(TypeReference t) => "TI:" + t.FullName;

    private readonly Dictionary<string, string> slotyInterfejsow = new Dictionary<string, string>();

    // Zmienne, pola i parametry typu klasy iteratora też trafiają do TI:<typ> (np. „d__4 V_0” w GetEnumerator).
    private string SlotInterfejsow(TypeReference t)
    {
        if (t == null || t is GenericInstanceType || t is GenericParameter || t is ArrayType || t.IsPrimitive) return null;
        if (t is ByReferenceType br) return SlotInterfejsow(br.ElementType);
        if (slotyInterfejsow.TryGetValue(t.FullName, out var z)) return z;
        string s = null;
        TypeDefinition d = null;
        try { d = t.Resolve(); } catch { }
        var ig = d != null && d.HasInterfaces ? d.Interfaces.Select(x => x.InterfaceType).FirstOrDefault(Kolekcja) : null;
        if (ig != null)
        {
            s = NazwaSlotuInterfejsow(d);
            ZanotujTyp(s, ig);
        }
        slotyInterfejsow[t.FullName] = s;
        return s;
    }

    private bool JestKolekcja(string s) => typSlotu.TryGetValue(s, out var t) && t.StartsWith("KOL:");
    private bool JestTablicaSlot(string s) => typSlotu.TryGetValue(s, out var t) && t.TrimEnd('&').EndsWith("[]") && !t.StartsWith("TKOL:");
    private bool JestTablicaKolekcji(string s) => typSlotu.TryGetValue(s, out var t) && t.StartsWith("TKOL:");

    private void ZanotujTyp(string slot, TypeReference t)
    {
        if (slot == null || typSlotu.ContainsKey(slot)) return;
        typSlotu[slot] = Kolekcja(t) ? "KOL:" + t.FullName : TablicaKolekcji(t) ? "TKOL:" + t.FullName : t.FullName;
        var u = t is ByReferenceType br ? br.ElementType : t;
        if (Kolekcja(u)) { typyKol[slot] = (GenericInstanceType)u; NowaKolekcja(slot); }
        else if (TablicaKolekcji(u)) ZanotujTyp(Element(slot), ((ArrayType)u).ElementType);
    }

    private string SlotArg(MethodDefinition m, int idx)
    {
        int p = m.HasThis ? idx - 1 : idx;
        // this w typie implementującym IEnumerable<ushort> (iterator: GetEnumerator zwraca this).
        if (p < 0) return m.DeclaringType.HasInterfaces ? SlotInterfejsow(m.DeclaringType) : null;
        var par = m.Parameters[p];
        if (!Sledzony(par.ParameterType)) return SlotInterfejsow(par.ParameterType);
        var slot = Param(m, p);
        ZanotujTyp(slot, par.ParameterType);
        return slot;
    }

    private string SlotZmiennej(MethodDefinition m, VariableDefinition v)
    {
        if (!Sledzony(v.VariableType)) return SlotInterfejsow(v.VariableType);
        var slot = Zmienna(m, v.Index);
        ZanotujTyp(slot, v.VariableType);
        return slot;
    }

    private string SlotPola(FieldReference f)
    {
        if (!Sledzony(f.FieldType)) return SlotInterfejsow(f.FieldType);
        var slot = Pole(f);
        ZanotujTyp(slot, f.FieldType);
        return slot;
    }

    // Wywołania i pola na kolekcjach z ushort: instrukcja → miejsca obiektu kolekcji (this).
    public readonly Dictionary<Instruction, HashSet<string>> NaKolekcji = new Dictionary<Instruction, HashSet<string>>();
    // box uint16 → miejsca pakowanej wartości (poszerzane na box uint32, gdy to numer).
    public readonly Dictionary<Instruction, HashSet<string>> Pudelka = new Dictionary<Instruction, HashSet<string>>();
    // newarr ushort → miejsce tej tablicy („N:…”).
    public readonly Dictionary<Instruction, string> NoweTablice = new Dictionary<Instruction, string>();
    // Wywołania metod generycznych z ushort/kolekcją w argumentach: instrukcja → prefiks miejsc V_g ("GM:…#g").
    public readonly Dictionary<Instruction, string> MetodyGeneryczne = new Dictionary<Instruction, string>();
    // Odwołania do pól typu generycznego (np. FastList<ushort>.m_buffer, m_size) – do zmiany typu deklarującego.

    public bool NaszeArray16(TypeReference t) =>
        t is GenericInstanceType g && g.ElementType.Name == "Array16`1" && g.GenericArguments.Count == 1 && TypyElementow.Contains(g.GenericArguments[0].Name);

    private void Krok(MethodDefinition m, Instruction i, Stos s)
    {
        var op = i.OpCode;
        switch (op.Code)
        {
            case Code.Ldarg: case Code.Ldarg_S: case Code.Ldarg_0: case Code.Ldarg_1: case Code.Ldarg_2: case Code.Ldarg_3:
            case Code.Ldarga: case Code.Ldarga_S:
                s.W.Add(Ze(SlotArg(m, IndeksArg(m, i))));
                return;
            case Code.Starg: case Code.Starg_S:
                Wlej(Zdejmij(s), SlotArg(m, IndeksArg(m, i)));
                return;
            case Code.Ldloc: case Code.Ldloc_S: case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3:
            case Code.Ldloca: case Code.Ldloca_S:
                s.W.Add(Ze(SlotZmiennej(m, ZmiennaInstrukcji(m, i))));
                return;
            case Code.Stloc: case Code.Stloc_S: case Code.Stloc_0: case Code.Stloc_1: case Code.Stloc_2: case Code.Stloc_3:
                Wlej(Zdejmij(s), SlotZmiennej(m, ZmiennaInstrukcji(m, i)));
                return;
            case Code.Ldfld: case Code.Ldflda:
            {
                var obj = Zdejmij(s);
                var fr = (FieldReference)i.Operand;
                // Pole kolekcji generycznej (FastList<ushort>.m_buffer, m_size…): zapamiętujemy obiekt, a tablica T[]
                // staje się tablicą, której element = element tej kolekcji.
                if (fr.DeclaringType is GenericInstanceType kol && Kolekcja(kol))
                {
                    Dopisz(NaKolekcji, i, obj.Sloty);
                    var wynik = new Wartosc();
                    if (fr.FieldType is ArrayType at && at.ElementType is GenericParameter gp && gp.Position < kol.GenericArguments.Count &&
                        Sledzony(kol.GenericArguments[gp.Position]))
                        foreach (var c in obj.Sloty)
                        {
                            var ct = "CT:" + c + "#" + gp.Position;
                            ZanotujTyp(ct, new ArrayType(kol.GenericArguments[gp.Position]));
                            Polacz(Element(ct), EK(c, gp.Position));
                            wynik.Sloty.Add(ct);
                        }
                    // Pole typu T (ValueTuple.Item1, KeyValuePair.key…) = element kolekcji.
                    else if (fr.FieldType is GenericParameter fg && fg.Position < kol.GenericArguments.Count)
                        foreach (var c in obj.Sloty) wynik.Sloty.Add(EK(c, fg.Position));
                    s.W.Add(wynik);
                    return;
                }
                s.W.Add(Ze(SlotPola(fr)));
                return;
            }
            case Code.Ldelem_Ref:
            {
                // Tablica kolekcji (np. FastList<ushort>[] m_serviceBuildings): wynik = element tablicy.
                Zdejmij(s); var tab = Zdejmij(s);
                var wynik = new Wartosc();
                foreach (var t in tab.Sloty)
                    if (JestTablicaKolekcji(t))
                    {
                        var e = Element(t);
                        if (!typSlotu.ContainsKey(e)) { typSlotu[e] = "KOL:" + typSlotu[t].Substring(5).TrimEnd(']').TrimEnd('['); NowaKolekcja(e); }
                        wynik.Sloty.Add(e);
                    }
                s.W.Add(wynik);
                return;
            }
            case Code.Stelem_Ref:
            {
                var v = Zdejmij(s); Zdejmij(s); var tab = Zdejmij(s);
                foreach (var t in tab.Sloty)
                    if (JestTablicaKolekcji(t))
                    {
                        var e = Element(t);
                        if (!typSlotu.ContainsKey(e)) { typSlotu[e] = "KOL:" + typSlotu[t].Substring(5).TrimEnd(']').TrimEnd('['); NowaKolekcja(e); }
                        Wlej(v, e);
                    }
                return;
            }
            case Code.Ldsfld: case Code.Ldsflda:
                s.W.Add(Ze(SlotPola((FieldReference)i.Operand)));
                return;
            case Code.Stfld:
            {
                var v = Zdejmij(s); var obj = Zdejmij(s);
                var fr = (FieldReference)i.Operand;
                if (fr.DeclaringType is GenericInstanceType kol && Kolekcja(kol))
                {
                    Dopisz(NaKolekcji, i, obj.Sloty);
                    if (fr.FieldType is GenericParameter fg && fg.Position < kol.GenericArguments.Count)
                        foreach (var c in obj.Sloty) Wlej(v, EK(c, fg.Position));
                    return;
                }
                Wlej(v, SlotPola(fr));
                return;
            }
            case Code.Stsfld:
                Wlej(Zdejmij(s), SlotPola((FieldReference)i.Operand));
                return;
            case Code.Ldelem_U2: case Code.Ldelem_I2: case Code.Ldelem_Any: case Code.Ldelema:
            {
                var indeks = Zdejmij(s); var tab = Zdejmij(s);
                bool ushortElem = op.Code == Code.Ldelem_U2 || op.Code == Code.Ldelem_I2 ||
                                  (i.Operand is TypeReference te && te.MetadataType == MetadataType.UInt16);
                if ((op.Code == Code.Ldelema || op.Code == Code.Ldelem_Any) && i.Operand is TypeReference et && TypyElementow.Contains(et.Name))
                    foreach (var x in indeks.Sloty) Polacz(x, Korzen);
                var wynik = new Wartosc();
                if (ushortElem)
                {
                    Dopisz(Tablice, i, tab.Sloty);
                    foreach (var t in tab.Sloty) { var e = Element(t); Zanotuj(e, "uint16[]-element"); wynik.Sloty.Add(e); }
                }
                s.W.Add(wynik);
                return;
            }
            case Code.Stelem_I2: case Code.Stelem_Any:
            {
                var v = Zdejmij(s); Zdejmij(s); var tab = Zdejmij(s);
                bool ushortElem = op.Code == Code.Stelem_I2 || (i.Operand is TypeReference te && te.MetadataType == MetadataType.UInt16);
                if (ushortElem)
                {
                    Dopisz(Tablice, i, tab.Sloty);
                    foreach (var t in tab.Sloty) { var e = Element(t); Zanotuj(e, "uint16[]-element"); Wlej(v, e); }
                }
                return;
            }
            case Code.Stobj: case Code.Stind_I2:
            {
                var v = Zdejmij(s); var adr = Zdejmij(s);
                bool u16 = op.Code == Code.Stind_I2 || (i.Operand is TypeReference to && to.MetadataType == MetadataType.UInt16);
                if (u16) { Dopisz(Adresy, i, adr.Sloty); foreach (var a in adr.Sloty) Wlej(v, a); }
                return;
            }
            // box/castclass/isinst przenoszą tożsamość wartości (np. box enumeratora-struktury w GetEnumerator, (object)numer).
            case Code.Box: case Code.Castclass: case Code.Isinst:
            {
                var v = Zdejmij(s);
                if (op.Code == Code.Box && i.Operand is TypeReference bt && bt.MetadataType == MetadataType.UInt16) Dopisz(Pudelka, i, v.Sloty);
                var w = v.Kopia();
                s.W.Add(w);
                return;
            }
            case Code.Unbox_Any:
            {
                // (ushort)obiekt: wynik zależy od miejsca, do którego trafia (Konsumenci) – jak conv.u2.
                var v = Zdejmij(s);
                var w = v.Kopia();
                if (i.Operand is TypeReference ut && ut.MetadataType == MetadataType.UInt16) { w.Sloty.Clear(); w.Zrodla.Add(i); }
                s.W.Add(w);
                return;
            }
            case Code.Stind_Ref:
            {
                // Zapis referencji przez adres (out ushort[] segments, ref FastList<ushort>…).
                var v = Zdejmij(s); var adr = Zdejmij(s);
                foreach (var a in adr.Sloty) Wlej(v, a);
                return;
            }
            case Code.Ldind_Ref:
            {
                var adr = Zdejmij(s);
                var w = new Wartosc(); w.Sloty.UnionWith(adr.Sloty);
                s.W.Add(w);
                return;
            }
            case Code.Ldobj: case Code.Ldind_U2: case Code.Ldind_I2:
            {
                var adr = Zdejmij(s);
                bool u16 = op.Code != Code.Ldobj || (i.Operand is TypeReference to && to.MetadataType == MetadataType.UInt16);
                var w = new Wartosc();
                if (u16) { Dopisz(Adresy, i, adr.Sloty); w.Sloty.UnionWith(adr.Sloty); }
                s.W.Add(w);
                return;
            }
            case Code.Newarr:
            {
                Zdejmij(s);
                var w = new Wartosc();
                if (((TypeReference)i.Operand).MetadataType == MetadataType.UInt16 || Kolekcja((TypeReference)i.Operand)) w.Zrodla.Add(i);
                // Własne miejsce nowej tablicy ushort[] (inicjalizator „new ushort[] { a, b }”: dup + stelem.i2).
                if (((TypeReference)i.Operand).MetadataType == MetadataType.UInt16)
                {
                    var n = "N:" + Kontekst;
                    Zanotuj(n, "System.UInt16[]");
                    NoweTablice[i] = n;
                    w.Sloty.Add(n);
                }
                s.W.Add(w);
                return;
            }
            case Code.Dup:
                s.W.Add(s.W.Count > 0 ? s.W[s.W.Count - 1].Kopia() : new Wartosc());
                return;
            case Code.Conv_U2: case Code.Conv_I2: case Code.Conv_Ovf_U2: case Code.Conv_Ovf_U2_Un: case Code.Conv_Ovf_I2: case Code.Conv_Ovf_I2_Un:
            {
                // Rzutowanie do 16 bitów: tożsamość wartości zostaje, a instrukcja jest kandydatem do usunięcia.
                var v = Zdejmij(s);
                var w = v.Kopia();
                w.Zrodla.Add(i);
                s.W.Add(w);
                return;
            }
            case Code.Conv_U4: case Code.Conv_I4: case Code.Conv_U: case Code.Conv_I:
                return; // przenosi tożsamość bez zmian
            case Code.Ret:
                if (m.ReturnType.MetadataType != MetadataType.Void)
                {
                    var v = Zdejmij(s);
                    if (Ushort(m.ReturnType) || UshortTab(m.ReturnType)) { var r = Zwrot(m); Zanotuj(r, "return " + m.ReturnType.FullName); Wlej(v, r); }
                    else if (Sledzony(m.ReturnType)) { var r = Zwrot(m); ZanotujTyp(r, m.ReturnType); Wlej(v, r); }
                }
                return;
            case Code.Beq: case Code.Beq_S: case Code.Bne_Un: case Code.Bne_Un_S: case Code.Ceq:
            {
                var a = Zdejmij(s); var b = Zdejmij(s);
                foreach (var x in a.Sloty) foreach (var y in b.Sloty) Polacz(x, y);
                if (op.Code == Code.Ceq) s.W.Add(new Wartosc());
                return;
            }
            case Code.Ldftn: case Code.Ldvirtftn:
            {
                if (op.Code == Code.Ldvirtftn) Zdejmij(s);
                var md = (i.Operand as MethodReference)?.Resolve();
                if (md != null && md.Module == m.Module) Delegaty.Add(new KeyValuePair<MethodDefinition, Instruction>(md, i));
                s.W.Add(new Wartosc());
                return;
            }
            case Code.Call: case Code.Callvirt: case Code.Newobj:
                Wywolanie(i, s);
                return;
        }
        int zdejm = Zdejmowane(i, s);
        for (int k = 0; k < zdejm; k++) Zdejmij(s);
        int poloz = Kladzione(i);
        for (int k = 0; k < poloz; k++) s.W.Add(new Wartosc());
    }

    private void Wywolanie(Instruction i, Stos s)
    {
        var mr = (MethodReference)i.Operand;
        int n = mr.Parameters.Count;
        // Delegat: ldftn M; newobj D::.ctor → M ma tę samą sygnaturę co D.Invoke.
        // Delegat generyczny (Func<ushort,…>, Action<…>, Predicate<…>): parametr Invoke „T” to NIE jedno miejsce na cały moduł –
        // inaczej wszystkie lambdy Func<ushort,…> w modzie łączyły się ze sobą (TLM: lambda na numerach linii poszerzona do
        // uint przez inną lambdę na numerach budynków → ArrayTypeMismatchException w panelu pobliskich linii, GitHub #7).
        // Każdy taki delegat dostaje własne miejsce DG (jak kolekcja: element j = argument generyczny j), a metoda generyczna,
        // do której trafia (Select, Where…), łączy je ze swoimi parametrami generycznymi.
        string dgSlot = null;
        if (i.OpCode.Code == Code.Newobj && i.Previous != null && (i.Previous.OpCode.Code == Code.Ldftn || i.Previous.OpCode.Code == Code.Ldvirtftn))
        {
            try
            {
                var invoke = mr.DeclaringType.Resolve()?.Methods.FirstOrDefault(x => x.Name == "Invoke");
                var cel = (MethodReference)i.Previous.Operand;
                if (invoke != null && invoke.Parameters.Count == cel.Parameters.Count)
                {
                    if (mr.DeclaringType is GenericInstanceType dgt && Kolekcja(dgt))
                    {
                        dgSlot = "DG:" + Kontekst;
                        ZanotujTyp(dgSlot, dgt);
                        for (int k = 0; k < cel.Parameters.Count; k++)
                        {
                            var tc = cel.Parameters[k].ParameterType;
                            if (!Sledzony(tc)) continue;
                            ZanotujTyp(Param(cel, k), tc);
                            if (invoke.Parameters[k].ParameterType is GenericParameter gp) Polacz(Param(cel, k), EK(dgSlot, gp.Position));
                            else Polacz(Param(cel, k), Param(invoke, k));
                        }
                        if (Sledzony(cel.ReturnType))
                        {
                            ZanotujTyp(Zwrot(cel), cel.ReturnType);
                            if (invoke.ReturnType is GenericParameter rgp) Polacz(Zwrot(cel), EK(dgSlot, rgp.Position));
                            else Polacz(Zwrot(cel), Zwrot(invoke));
                        }
                    }
                    else PolaczSygnatury(cel, invoke);
                }
            }
            catch { }
        }
        var arg = new Wartosc[n];
        for (int k = n - 1; k >= 0; k--) arg[k] = Zdejmij(s);
        Wartosc ten = null;
        if (mr.HasThis && i.OpCode.Code != Code.Newobj) ten = Zdejmij(s);

        // Metody generyczne z ushort (Array.IndexOf<ushort>, Enumerable.ToArray<ushort>…) – do obejrzenia, jeśli dotyczą numerów.
        // Każdy argument generyczny g metody = osobne miejsce V_g (dla tej instrukcji); parametry/zwrot łączymy z nim.
        if (mr is GenericInstanceMethod gim && gim.GenericArguments.Any(g => g.MetadataType == MetadataType.UInt16 || Kolekcja(g)))
        {
            var baza = "GM:" + Kontekst;
            MetodyGeneryczne[i] = baza;
            if (Kolekcja(mr.DeclaringType)) Dopisz(NaKolekcji, i, ten?.Sloty ?? new HashSet<string>());
            string V(int g)
            {
                var v = baza + "#" + g;
                if (!typSlotu.ContainsKey(v)) ZanotujTyp(v, gim.GenericArguments[g]);
                return v;
            }
            void Unifikuj(TypeReference pt, Wartosc w)
            {
                if (pt is ByReferenceType b) pt = b.ElementType;
                if (pt is GenericParameter gp && gp.Type == GenericParameterType.Method) { Wlej(w, V(gp.Position)); return; }
                if (pt is ArrayType at && at.ElementType is GenericParameter ag && ag.Type == GenericParameterType.Method)
                {
                    foreach (var x in w.Sloty) if (JestTablicaSlot(x) || JestTablicaKolekcji(x)) Polacz(Element(x), V(ag.Position));
                    return;
                }
                if (pt is GenericInstanceType pg)
                    for (int j = 0; j < pg.GenericArguments.Count; j++)
                        if (pg.GenericArguments[j] is GenericParameter jg && jg.Type == GenericParameterType.Method)
                            foreach (var x0 in w.Sloty)
                            {
                                var x = x0;
                                if (JestKolekcja(x)) Polacz(EK(x, j), V(jg.Position));
                                else if ((JestTablicaSlot(x) || JestTablicaKolekcji(x)) && j == 0) Polacz(Element(x), V(jg.Position));
                            }
            }
            var em = gim.ElementMethod;
            for (int k = 0; k < n; k++) Unifikuj(em.Parameters[k].ParameterType, arg[k]);
            if (ten != null && mr.HasThis) Unifikuj(em.DeclaringType, ten);
            if (i.OpCode.Code == Code.Newobj) { s.W.Add(new Wartosc()); return; }
            if (mr.ReturnType.MetadataType == MetadataType.Void) return;
            var rt0 = em.ReturnType;
            var wyn = new Wartosc();
            if (rt0 is GenericParameter rg && rg.Type == GenericParameterType.Method) wyn.Sloty.Add(V(rg.Position));
            else if (rt0 is ArrayType ra && ra.ElementType is GenericParameter rag && rag.Type == GenericParameterType.Method)
            {
                var r = baza + ":[]";
                ZanotujTyp(r, new ArrayType(gim.GenericArguments[rag.Position]));
                Polacz(Element(r), V(rag.Position));
                wyn.Sloty.Add(r);
            }
            else if (rt0 is GenericInstanceType rgi && rt0.ContainsGenericParameter)
            {
                var r = baza + ":R";
                ZanotujTyp(r, Inst(rgi, gim.GenericArguments, (gim.DeclaringType as GenericInstanceType)?.GenericArguments));
                for (int j = 0; j < rgi.GenericArguments.Count; j++)
                    if (rgi.GenericArguments[j] is GenericParameter jg && jg.Type == GenericParameterType.Method) Polacz(EK(r, j), V(jg.Position));
                wyn.Sloty.Add(r);
            }
            s.W.Add(wyn);
            return;
        }

        // Kolekcja generyczna z ushort: argumenty/wyniki typu T łączymy z elementem TEJ kolekcji (miejsca obiektu this).
        if (mr.DeclaringType is GenericInstanceType kol && Kolekcja(kol))
        {
            var obiekty = ten?.Sloty ?? new HashSet<string>();
            // Nowa kolekcja użyta od razu ze stosu (new List<ushort>(x), new HashSet…; dup) – własne miejsce, inaczej jej
            // argumenty i dalsze wywołania nie łączą się z niczym.
            if (i.OpCode.Code == Code.Newobj)
            {
                bool delegat = i.Previous != null && (i.Previous.OpCode.Code == Code.Ldftn || i.Previous.OpCode.Code == Code.Ldvirtftn);
                var nw = "NW:" + Kontekst;
                if (!delegat) ZanotujTyp(nw, kol);
                // (Delegaty Func/Action zostają jak były – ujednolica je UjednolicGeneryki.)
                if (!delegat) obiekty = new HashSet<string> { nw };
            }
            else if (kol.GenericArguments.Count == 1 && kol.GenericArguments[0] is GenericInstanceType) obiekty = new HashSet<string>(obiekty.Select(JakoPary));
            // „kolekcja ?? new ushort[0]” (AN LaneHelpers.GetSimilarLanes): tablica i kolekcja spotykają się na stosie
            // przed wywołaniem IEnumerable<T> – element tablicy = element kolekcji, inaczej zostaje ushort[]
            // podawane tam, gdzie po poszerzeniu oczekiwane jest IEnumerable<uint>.
            if (kol.GenericArguments.Count == 1 && i.OpCode.Code != Code.Newobj)
            {
                var kolO = obiekty.Where(JestKolekcja).ToList();
                if (kolO.Count > 0)
                    foreach (var x in obiekty.ToList())
                        if (JestTablicaSlot(x)) foreach (var c in kolO) Polacz(Element(x), EK(c, 0));
            }
            Dopisz(NaKolekcji, i, obiekty);
            for (int k = 0; k < n; k++)
            {
                var pt = mr.Parameters[k].ParameterType;
                if (pt is ByReferenceType pbr) pt = pbr.ElementType;
                if (pt is GenericParameter gp && gp.Position < kol.GenericArguments.Count && Sledzony(kol.GenericArguments[gp.Position]))
                    foreach (var c in obiekty) Wlej(arg[k], EK(c, gp.Position));
                // T[] (CopyTo, AddRange z tablicą) i IEnumerable<T>/ICollection<T> (AddRange, UnionWith…): elementy wspólne.
                else if (pt is ArrayType pat && pat.ElementType is GenericParameter agp && agp.Position < kol.GenericArguments.Count)
                {
                    foreach (var c in obiekty) foreach (var x in arg[k].Sloty) if (JestTablicaSlot(x) || JestTablicaKolekcji(x)) Polacz(Element(x), EK(c, agp.Position));
                }
                else if (pt is GenericInstanceType pgit)
                    for (int j = 0; j < pgit.GenericArguments.Count; j++)
                        if (pgit.GenericArguments[j] is GenericParameter jgp && jgp.Position < kol.GenericArguments.Count)
                            foreach (var c in obiekty)
                                foreach (var x in arg[k].Sloty)
                                    { if (JestKolekcja(x)) Polacz(EK(x, j), EK(c, jgp.Position)); else if (JestTablicaSlot(x) || JestTablicaKolekcji(x)) Polacz(Element(x), EK(c, jgp.Position)); }
            }
            if (i.OpCode.Code == Code.Newobj) { var w0 = Ze(dgSlot ?? obiekty.FirstOrDefault()); w0.Zrodla.Add(i); s.W.Add(w0); return; }
            if (mr.ReturnType.MetadataType == MetadataType.Void) return;
            var wynik = new Wartosc();
            var rt = mr.ReturnType;
            if (rt is GenericParameter rgp && rgp.Position < kol.GenericArguments.Count && Sledzony(kol.GenericArguments[rgp.Position]))
                foreach (var c in obiekty) wynik.Sloty.Add(EK(c, rgp.Position));
            else if (rt is ArrayType rat && rat.ElementType is GenericParameter tgp && tgp.Position < kol.GenericArguments.Count &&
                     Sledzony(kol.GenericArguments[tgp.Position]))
            {
                // ToArray() → ushort[] z elementami kolekcji.
                foreach (var c in obiekty)
                {
                    var ct = "CT:" + c + "#" + tgp.Position;
                    ZanotujTyp(ct, new ArrayType(kol.GenericArguments[tgp.Position]));
                    Polacz(Element(ct), EK(c, tgp.Position));
                    wynik.Sloty.Add(ct);
                }
            }
            else if (rt is GenericInstanceType && rt.ContainsGenericParameter)
            {
                // Enumerator, KeyValuePair, KeyCollection… – nowe „kolekcje” z tymi samymi elementami (pozycje argumentów zgodne).
                foreach (var c in obiekty)
                {
                    var w = "W:" + c + ":" + mr.Name;
                    ZanotujTyp(w, Inst(rt, null, kol.GenericArguments));
                    for (int p = 0; p < 2; p++) Polacz(EK(w, p), EK(c, p));
                    wynik.Sloty.Add(w);
                }
            }
            s.W.Add(wynik);
            return;
        }

        // Serializer gry (EncodedArray.*, DataSerializer): wspólny dla numerów i buforów/flag – NIE łączy miejsc.
        // Zapisujemy: zapis (argument) i odczyt (wynik jako źródło – konsumenci powiedzą, czy to numer obiektu).
        if (JestSerializerem(mr.DeclaringType))
        {
            if (n > 0)
            {
                Dopisz(Zapisy, i, arg[n - 1].Sloty);
                if (!ZrodlaZapisow.TryGetValue(i, out var zz)) ZrodlaZapisow[i] = zz = new HashSet<Instruction>();
                zz.UnionWith(arg[n - 1].Zrodla);
            }
            if (i.OpCode.Code == Code.Newobj) { s.W.Add(new Wartosc()); return; }
            if (mr.ReturnType.MetadataType == MetadataType.Void) return;
            var w = new Wartosc();
            // ReadUInt16 w DataSerializer zwraca uint – liczy się każda metoda Read* zwracająca liczbę całkowitą.
            bool liczba = Ushort(mr.ReturnType) || mr.ReturnType.IsGenericParameter ||
                          (mr.Name.StartsWith("Read") && (mr.ReturnType.MetadataType == MetadataType.UInt32 || mr.ReturnType.MetadataType == MetadataType.Int32));
            if (liczba) { w.Zrodla.Add(i); Odczyty.Add(i); }
            s.W.Add(w);
            return;
        }

        if (NaszeArray16(mr.DeclaringType))
        {
            for (int k = 0; k < n; k++)
                if (Ushort(mr.Parameters[k].ParameterType)) Wlej(arg[k], Korzen);
            if (mr.ReturnType.MetadataType != MetadataType.Void)
                s.W.Add(mr.Name == "NextFreeItem" ? Ze(Korzen) : new Wartosc());
            if (i.OpCode.Code == Code.Newobj) s.W.Add(new Wartosc());
            return;
        }

        // number.Equals(other), number.CompareTo(other), number.ToString(): the address of a number that became 32-bit needs the
        // methods of UInt32. The parameter used to be one place for the whole mod and ended as UInt16.Equals(UInt32), which does not exist.
        if (ten != null && mr.DeclaringType.MetadataType == MetadataType.UInt16)
        {
            Dopisz(OnNumber, i, ten.Sloty);
            for (int k = 0; k < n; k++) if (Ushort(mr.Parameters[k].ParameterType)) foreach (var x in ten.Sloty) Wlej(arg[k], x);
            if (mr.ReturnType.MetadataType != MetadataType.Void) s.W.Add(new Wartosc());
            return;
        }

        for (int k = 0; k < n; k++)
            if (Sledzony(mr.Parameters[k].ParameterType))
            {
                var p = Param(mr, k);
                ZanotujTyp(p, mr.Parameters[k].ParameterType);
                Wlej(arg[k], p);
            }
        if (i.OpCode.Code == Code.Newobj)
        {
            // Obiekt typu implementującego IEnumerable<ushort>/IEnumerator<ushort> (np. iterator yield): miejsce „TI:<typ>”,
            // którego elementy łączą się z implementacjami (get_Current) i z miejscami, do których obiekt trafia.
            var ti = SlotInterfejsow(mr.DeclaringType);
            s.W.Add(ti == null ? new Wartosc() : Ze(ti));
            return;
        }
        if (mr.ReturnType.MetadataType == MetadataType.Void) return;
        if (Sledzony(mr.ReturnType))
        {
            var r = Zwrot(mr);
            ZanotujTyp(r, mr.ReturnType);
            s.W.Add(Ze(r));
        }
        else
        {
            // Wynik typu iteratora z IEnumerable<ushort> (np. KianCommons NetUtil.IterateSegments → NodeSegmentIterator):
            // miejsce „TI:<typ>”, inaczej przekazanie go do Select<ushort,…>/ToList<ushort> nie łączy się z jego elementami –
            // typ dostaje IEnumerable<uint>, a wywołanie zostaje przy <ushort> (Mono wysypuje grę przy wywołaniu interfejsu).
            var ti = SlotInterfejsow(mr.ReturnType);
            s.W.Add(ti == null ? new Wartosc() : Ze(ti));
        }
    }

    // Methods of System.UInt16 called on the address of a number -> places of that number.
    public readonly Dictionary<Instruction, HashSet<string>> OnNumber = new Dictionary<Instruction, HashSet<string>>();

    // For FixedTables: places that a value put on the stack by an instruction comes from. null = not collected (the game itself).
    public Dictionary<Instruction, HashSet<string>> Pushed;

    internal static int IndeksArg(MethodDefinition m, Instruction i)
    {
        switch (i.OpCode.Code)
        {
            case Code.Ldarg_0: return 0;
            case Code.Ldarg_1: return 1;
            case Code.Ldarg_2: return 2;
            case Code.Ldarg_3: return 3;
        }
        var p = (ParameterDefinition)i.Operand;
        return p.Index + (m.HasThis ? 1 : 0);
    }

    public static VariableDefinition ZmiennaInstrukcji(MethodDefinition m, Instruction i)
    {
        switch (i.OpCode.Code)
        {
            case Code.Ldloc_0: case Code.Stloc_0: return m.Body.Variables[0];
            case Code.Ldloc_1: case Code.Stloc_1: return m.Body.Variables[1];
            case Code.Ldloc_2: case Code.Stloc_2: return m.Body.Variables[2];
            case Code.Ldloc_3: case Code.Stloc_3: return m.Body.Variables[3];
        }
        return (VariableDefinition)i.Operand;
    }

    private static int Zdejmowane(Instruction i, Stos s) => Zdejmowane(i, s.W.Count);
    internal static int Zdejmowane(Instruction i, int onStack)
    {
        switch (i.OpCode.StackBehaviourPop)
        {
            case StackBehaviour.Pop0: return 0;
            case StackBehaviour.Pop1: case StackBehaviour.Popi: case StackBehaviour.Popref: return 1;
            case StackBehaviour.Pop1_pop1: case StackBehaviour.Popi_pop1: case StackBehaviour.Popi_popi: case StackBehaviour.Popi_popi8:
            case StackBehaviour.Popi_popr4: case StackBehaviour.Popi_popr8: case StackBehaviour.Popref_pop1: case StackBehaviour.Popref_popi:
                return 2;
            case StackBehaviour.Popi_popi_popi: case StackBehaviour.Popref_popi_popi: case StackBehaviour.Popref_popi_popi8:
            case StackBehaviour.Popref_popi_popr4: case StackBehaviour.Popref_popi_popr8: case StackBehaviour.Popref_popi_popref:
                return 3;
            case StackBehaviour.PopAll: return onStack;
            default: return 0;
        }
    }

    internal static int Kladzione(Instruction i)
    {
        switch (i.OpCode.StackBehaviourPush)
        {
            case StackBehaviour.Push0: return 0;
            case StackBehaviour.Push1_push1: return 2;
            default: return 1;
        }
    }

    public static IEnumerable<TypeDefinition> Wszystkie(IEnumerable<TypeDefinition> typy)
    {
        foreach (var t in typy)
        {
            yield return t;
            foreach (var z in Wszystkie(t.NestedTypes)) yield return z;
        }
    }
}