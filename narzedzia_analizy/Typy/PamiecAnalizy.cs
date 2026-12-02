using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

// PamiÄ™Ä‡ wyniku analizy gry (najdĹ‚uĹĽsza czÄ™Ĺ›Ä‡ startu w peĹ‚nym trybie, ~17 s).
// Wynik wolno uĹĽyÄ‡ TYLKO dla dokĹ‚adnie tego samego kodu: klucz = wersja Ĺ‚atki + odcisk caĹ‚ego kodu (kaĹĽda instrukcja
// kaĹĽdej metody, z operandami) przekazanego przez PatchLoader â€“ juĹĽ po Ĺ‚atkach innych modĂłw (FPS Booster, Skyveâ€¦).
// Jakakolwiek rĂłĹĽnica â†’ peĹ‚na analiza jak dotÄ…d. Instrukcje zapisujemy jako (metoda, numer instrukcji w ciele).
public static class PamiecAnalizy
{
    private const int Format = 2;

    // Odcisk kodu moduĹ‚Ăłw (przed jakÄ…kolwiek naszÄ… zmianÄ…).
    public static string Odcisk(string wersjaLatki, params ModuleDefinition[] moduly)
    {
        using (var md5 = MD5.Create())
        {
            var bufor = new MemoryStream();
            var w = new BinaryWriter(bufor, Encoding.UTF8);
            w.Write(Format); w.Write(wersjaLatki ?? "");
            foreach (var mod in moduly)
            {
                w.Write(mod.Name);
                foreach (var t in AnalizaId.Wszystkie(mod.Types))
                {
                    w.Write(t.FullName);
                    foreach (var f in t.Fields) { w.Write(f.Name); w.Write(f.FieldType.FullName); }
                    foreach (var m in t.Methods)
                    {
                        w.Write(m.FullName);
                        if (!m.HasBody) { w.Write(-1); continue; }
                        var b = m.Body;
                        w.Write(b.Instructions.Count); w.Write(b.Variables.Count);
                        foreach (var v in b.Variables) w.Write(v.VariableType.FullName);
                        foreach (var i in b.Instructions)
                        {
                            w.Write((short)i.OpCode.Value);
                            OpisOperandu(w, i.Operand);
                        }
                        foreach (var h in b.ExceptionHandlers) { w.Write((int)h.HandlerType); w.Write(h.TryStart?.Offset ?? -1); w.Write(h.HandlerStart?.Offset ?? -1); }
                    }
                }
                // Co jakiĹ› czas wypychamy do skrĂłtu, ĹĽeby nie trzymaÄ‡ caĹ‚ego opisu w pamiÄ™ci.
                w.Flush(); var dane = bufor.ToArray(); md5.TransformBlock(dane, 0, dane.Length, null, 0); bufor.SetLength(0);
            }
            w.Flush(); var reszta = bufor.ToArray(); md5.TransformFinalBlock(reszta, 0, reszta.Length);
            return BitConverter.ToString(md5.Hash).Replace("-", "");
        }
    }

    private static void OpisOperandu(BinaryWriter w, object o)
    {
        switch (o)
        {
            case null: w.Write("~"); break;
            case MemberReference r: w.Write(r.FullName); break;
            case Instruction ins: w.Write("@" + ins.Offset); break;
            case Instruction[] tab: w.Write(tab.Length); foreach (var x in tab) w.Write(x.Offset); break;
            case VariableDefinition v: w.Write("v" + v.Index); break;
            case ParameterDefinition p: w.Write("p" + p.Index); break;
            default: w.Write(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)); break;
        }
    }

    // Indeks instrukcji: metoda (klucz) + pozycja w ciele â€“ identyczny dla tego samego kodu przy kaĹĽdym starcie.
    private sealed class Mapa
    {
        public readonly Dictionary<Instruction, KeyValuePair<int, int>> DoNumeru = new Dictionary<Instruction, KeyValuePair<int, int>>();
        public readonly List<string> Metody = new List<string>();
        public readonly List<IList<Instruction>> Ciala = new List<IList<Instruction>>();
        public readonly List<MethodDefinition> Definicje = new List<MethodDefinition>();

        public Mapa(ModuleDefinition[] moduly, bool wstecz)
        {
            foreach (var mod in moduly)
                foreach (var t in AnalizaId.Wszystkie(mod.Types))
                    foreach (var m in t.Methods)
                    {
                        if (!m.HasBody) continue;
                        int nr = Metody.Count;
                        Metody.Add(mod.Name + "|" + m.FullName);
                        Ciala.Add(m.Body.Instructions);
                        Definicje.Add(m);
                        if (wstecz)
                        {
                            var ins = m.Body.Instructions;
                            for (int k = 0; k < ins.Count; k++) DoNumeru[ins[k]] = new KeyValuePair<int, int>(nr, k);
                        }
                    }
        }
    }

    public static void Zapisz(string plik, string klucz, AnalizaId a, params ModuleDefinition[] moduly)
    {
        var mapa = new Mapa(moduly, true);
        using (var w = new BinaryWriter(File.Create(plik), Encoding.UTF8))
        {
            w.Write(Format); w.Write(klucz);
            w.Write(mapa.Metody.Count); foreach (var m in mapa.Metody) w.Write(m);
            ZapiszNapisy(w, a.SlotyId());
            ZapiszNapisy(w, a.PodwojneUzyte);
            ZapiszNapisy(w, a.Podwojne);
            w.Write(a.GenerykiUshort.Count);
            foreach (var kv in a.GenerykiUshort) { w.Write(kv.Key); ZapiszNapisy(w, kv.Value); }
            ZapiszMape(w, mapa, a.Konsumenci);
            ZapiszMape(w, mapa, a.Tablice);
            ZapiszMape(w, mapa, a.Adresy);
            ZapiszMape(w, mapa, a.Zapisy);
            ZapiszMape(w, mapa, a.NaKolekcji);
            ZapiszMape(w, mapa, a.Pudelka);
            ZapiszMapeNapisu(w, mapa, a.NoweTablice);
            ZapiszMapeNapisu(w, mapa, a.MetodyGeneryczne);
            w.Write(a.Delegaty.Count);
            foreach (var kv in a.Delegaty)
            {
                int met = mapa.Metody.IndexOf(kv.Key.Module.Name + "|" + kv.Key.FullName);
                if (met < 0) throw new InvalidDataException("delegat spoza moduĹ‚Ăłw");
                w.Write(met); ZapiszInstr(w, mapa, kv.Value);
            }
            var odczyty = new List<Instruction>(a.Odczyty);
            w.Write(odczyty.Count); foreach (var i in odczyty) ZapiszInstr(w, mapa, i);
            w.Write(a.ZrodlaZapisow.Count);
            foreach (var kv in a.ZrodlaZapisow)
            {
                ZapiszInstr(w, mapa, kv.Key);
                w.Write(kv.Value.Count); foreach (var i in kv.Value) ZapiszInstr(w, mapa, i);
            }
        }
    }

    // null = brak pamiÄ™ci, inny klucz albo niezgodnoĹ›Ä‡ (wtedy peĹ‚na analiza).
    public static AnalizaId Wczytaj(string plik, string klucz, Func<AnalizaId> nowa, params ModuleDefinition[] moduly)
    {
        if (!File.Exists(plik)) return null;
        using (var r = new BinaryReader(File.OpenRead(plik), Encoding.UTF8))
        {
            if (r.ReadInt32() != Format || r.ReadString() != klucz) return null;
            var mapa = new Mapa(moduly, false);
            int ileMetod = r.ReadInt32();
            if (ileMetod != mapa.Metody.Count) return null;
            for (int k = 0; k < ileMetod; k++) if (r.ReadString() != mapa.Metody[k]) return null;
            var a = nowa();
            a.OdtworzId(CzytajNapisy(r));
            a.PodwojneUzyte.UnionWith(CzytajNapisy(r));
            a.Podwojne.UnionWith(CzytajNapisy(r));
            int ileGen = r.ReadInt32();
            for (int k = 0; k < ileGen; k++) { var key = r.ReadString(); a.GenerykiUshort.Add(new KeyValuePair<string, HashSet<string>>(key, new HashSet<string>(CzytajNapisy(r)))); }
            CzytajMape(r, mapa, a.Konsumenci);
            CzytajMape(r, mapa, a.Tablice);
            CzytajMape(r, mapa, a.Adresy);
            CzytajMape(r, mapa, a.Zapisy);
            CzytajMape(r, mapa, a.NaKolekcji);
            CzytajMape(r, mapa, a.Pudelka);
            CzytajMapeNapisu(r, mapa, a.NoweTablice);
            CzytajMapeNapisu(r, mapa, a.MetodyGeneryczne);
            int ileDel = r.ReadInt32();
            for (int k = 0; k < ileDel; k++)
            {
                int met = r.ReadInt32();
                if (met < 0 || met >= mapa.Definicje.Count) throw new InvalidDataException("zĹ‚y delegat w pamiÄ™ci");
                a.Delegaty.Add(new KeyValuePair<MethodDefinition, Instruction>(mapa.Definicje[met], CzytajInstr(r, mapa)));
            }
            int ileOdcz = r.ReadInt32();
            for (int k = 0; k < ileOdcz; k++) a.Odczyty.Add(CzytajInstr(r, mapa));
            int ileZr = r.ReadInt32();
            for (int k = 0; k < ileZr; k++)
            {
                var klu = CzytajInstr(r, mapa);
                int n = r.ReadInt32(); var zb = new HashSet<Instruction>();
                for (int j = 0; j < n; j++) zb.Add(CzytajInstr(r, mapa));
                a.ZrodlaZapisow[klu] = zb;
            }
            return a;
        }
    }

    private static void ZapiszNapisy(BinaryWriter w, IEnumerable<string> s)
    {
        var l = new List<string>(s); w.Write(l.Count); foreach (var x in l) w.Write(x);
    }

    private static List<string> CzytajNapisy(BinaryReader r)
    {
        int n = r.ReadInt32(); var l = new List<string>(n);
        for (int k = 0; k < n; k++) l.Add(r.ReadString());
        return l;
    }

    private static void ZapiszInstr(BinaryWriter w, Mapa m, Instruction i)
    {
        if (!m.DoNumeru.TryGetValue(i, out var nr)) throw new InvalidDataException("instrukcja spoza moduĹ‚Ăłw");
        w.Write(nr.Key); w.Write(nr.Value);
    }

    private static Instruction CzytajInstr(BinaryReader r, Mapa m)
    {
        int met = r.ReadInt32(), k = r.ReadInt32();
        if (met < 0 || met >= m.Ciala.Count || k < 0 || k >= m.Ciala[met].Count) throw new InvalidDataException("zĹ‚a instrukcja w pamiÄ™ci");
        return m.Ciala[met][k];
    }

    private static void ZapiszMape(BinaryWriter w, Mapa m, Dictionary<Instruction, HashSet<string>> d)
    {
        w.Write(d.Count);
        foreach (var kv in d) { ZapiszInstr(w, m, kv.Key); ZapiszNapisy(w, kv.Value); }
    }

    private static void ZapiszMapeNapisu(BinaryWriter w, Mapa m, Dictionary<Instruction, string> d)
    {
        w.Write(d.Count);
        foreach (var kv in d) { ZapiszInstr(w, m, kv.Key); w.Write(kv.Value ?? ""); w.Write(kv.Value == null); }
    }

    private static void CzytajMapeNapisu(BinaryReader r, Mapa m, Dictionary<Instruction, string> d)
    {
        int n = r.ReadInt32();
        for (int k = 0; k < n; k++) { var i = CzytajInstr(r, m); var s = r.ReadString(); d[i] = r.ReadBoolean() ? null : s; }
    }

    private static void CzytajMape(BinaryReader r, Mapa m, Dictionary<Instruction, HashSet<string>> d)
    {
        int n = r.ReadInt32();
        for (int k = 0; k < n; k++) { var i = CzytajInstr(r, m); d[i] = new HashSet<string>(CzytajNapisy(r)); }
    }
}
