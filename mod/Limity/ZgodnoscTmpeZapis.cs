using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using HarmonyLib;

namespace LimityBezGranic
{
    // Dane TM:PE w zapisie miasta (światła czasowe, strzałki, pierwszeństwo…) to obiekt Configuration zapisany
    // BinaryFormatterem .NET. Pełny tryb przerabia DLL TM:PE: pola z numerami węzłów/odcinków stają się 32-bitowe
    // (List<ushort> → List<uint>, Dictionary<ushort, …> → Dictionary<uint, …>). Miasto zapisane PRZED pełnym trybem
    // ma w danych stare typy, a BinaryFormatter (Mono, ObjectReader.SetObjectValue) wstawia odczytaną wartość prosto
    // w pole przez FieldInfo.SetValue – List<UInt16> nie da się wstawić do pola List<UInt32>, cała deserializacja
    // się przerywa i TM:PE gubi WSZYSTKIE swoje ustawienia (zgłoszenie GitHub #5).
    // SerializationBinder nie pomoże: typy z mscorlib (List`1, Dictionary`2) Mono rozpoznaje przez Type.GetType
    // z pominięciem Bindera. Surogaty natomiast są pytane dla każdego typu, a wartości obiektu z surogatem trafiają
    // do SerializationInfo (bez sprawdzania typu); ObjectManager woła SetObjectData po uzupełnieniu odwołań.
    // Naprawa: gdy zwykłe wczytanie się nie uda, wczytujemy jeszcze raz z surogatem dla klas TM:PE. Pola o zgodnym
    // typie ustawia od razu, a te ze starym typem 16-bit przelicza po zakończeniu deserializacji (wtedy słowniki są
    // już wypełnione – Dictionary uzupełnia się dopiero w OnDeserialization).
    internal static class ZgodnoscTmpeZapis
    {
        private static bool sprawdzone, przerobiony;
        private static Assembly tmpe;

        internal static void Zastosuj()
        {
            tmpe = null;
            foreach (var z in AppDomain.CurrentDomain.GetAssemblies())
                if (z.GetName().Name == "TrafficManager") { tmpe = z; break; }
            if (tmpe == null) return;
            if (!sprawdzone) { sprawdzone = true; przerobiony = Przerobiony(tmpe); }
            if (!przerobiony) return; // DLL nieprzerobiony (tryb podstawowy) – stare dane pasują same

            var tr = new HarmonyMethod(typeof(ZgodnoscTmpeZapis), nameof(Transpiler));
            int ile = 0;
            foreach (var cel in new[]
            {
                new[] { "TrafficManager.Lifecycle.SerializableDataExtension", "DeserializeData" },
                new[] { "TrafficManager.State.SerializableDataExtension", "DeserializeData" },
                new[] { "TrafficManager.State.SerializationUtil", "Deserialize" },
            })
            {
                var typ = tmpe.GetType(cel[0], false);
                var m = typ == null ? null : AccessTools.Method(typ, cel[1]);
                if (m == null) continue;
                var info = Harmony.GetPatchInfo(m);
                if (info != null && info.Transpilers.Any(p => p.owner == Latki.HarmonyId)) continue; // już założona (kolejne wczytanie)
                try { Latki.Harmony.Patch(m, transpiler: tr); ile++; }
                catch (Exception e) { Log.Blad("TM:PE zapis: łatka " + typ.Name + "." + cel[1] + ": " + e.Message); }
            }
            if (ile > 0) Log.Info("TM:PE zapis: przeliczanie starych danych 16-bit włączone (" + ile + " metod).");
        }

        // Przerobiony TM:PE: zapisywane klasy mają kolekcje z kluczem/elementem uint tam, gdzie oryginał ma ushort
        // (Configuration.TimedTrafficLights.nodeGroup).
        private static bool Przerobiony(Assembly tmpe)
        {
            var ttl = tmpe.GetType("TrafficManager.Configuration+TimedTrafficLights", false);
            var f = ttl?.GetField("nodeGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f != null && f.FieldType == typeof(List<uint>);
        }

        // Każde wywołanie BinaryFormatter/IFormatter.Deserialize(Stream) w metodzie → nasza Deserializuj.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instrukcje)
        {
            var nasza = AccessTools.Method(typeof(ZgodnoscTmpeZapis), nameof(Deserializuj));
            foreach (var i in instrukcje)
            {
                if ((i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && i.operand is MethodInfo m && m.Name == "Deserialize"
                    && typeof(IFormatter).IsAssignableFrom(m.DeclaringType))
                {
                    var p = m.GetParameters();
                    if (p.Length == 1 && p[0].ParameterType == typeof(Stream))
                    {
                        i.opcode = OpCodes.Call;
                        i.operand = nasza;
                    }
                }
                yield return i;
            }
        }

        internal static object Deserializuj(IFormatter formatter, Stream strumien)
        {
            long poczatek = strumien.CanSeek ? strumien.Position : -1;
            try
            {
                return formatter.Deserialize(strumien);
            }
            catch (Exception pierwszy)
            {
                if (poczatek < 0 || !przerobiony || tmpe == null) throw;
                var staryWybor = formatter.SurrogateSelector;
                var sur = new Surogat();
                try
                {
                    strumien.Position = poczatek;
                    formatter.SurrogateSelector = new Wybor(sur, staryWybor);
                    // Bezpiecznik: drugie wczytanie w osobnym wątku z limitem czasu – gdyby ObjectManager Mono utknął
                    // (nieznany układ danych), gra się nie zawiesza; TM:PE dostaje pierwotny błąd jak bez poprawki.
                    object wynik = null; Exception blad = null;
                    var watek = new System.Threading.Thread(() =>
                    {
                        try { wynik = formatter.Deserialize(strumien); } catch (Exception e) { blad = e; }
                    }, 16 * 1024 * 1024);
                    watek.IsBackground = true;
                    watek.Start();
                    if (!watek.Join(TimeSpan.FromSeconds(60)))
                    {
                        try { watek.Abort(); } catch { }
                        throw new TimeoutException("przeliczanie trwało ponad 60 s – przerwane");
                    }
                    if (blad != null) throw blad;
                    int ile = sur.Dokoncz();
                    Log.Info("TM:PE zapis: dane zapisane przed pełnym trybem (numery 16-bit) przeliczone na 32-bit – pól: " + ile + ".");
                    return wynik;
                }
                catch (Exception drugi)
                {
                    Log.Blad("TM:PE zapis: nie udało się przeliczyć starych danych: " + drugi + "\nPierwotny błąd: " + pierwszy.Message);
                    strumien.Position = poczatek;
                    throw;
                }
                finally
                {
                    formatter.SurrogateSelector = staryWybor;
                }
            }
        }

        // Surogat tylko dla klas z TM:PE (bez ISerializable – te same czytają swoje dane).
        private sealed class Wybor : ISurrogateSelector
        {
            private readonly Surogat sur;
            private ISurrogateSelector nastepny;
            internal Wybor(Surogat sur, ISurrogateSelector nastepny) { this.sur = sur; this.nastepny = nastepny; }

            public void ChainSelector(ISurrogateSelector selector) { nastepny = selector; }
            public ISurrogateSelector GetNextSelector() => nastepny;

            public ISerializationSurrogate GetSurrogate(Type type, StreamingContext context, out ISurrogateSelector selector)
            {
                // Bez tablic: ObjectManager pyta o surogat dla KAŻDEGO obiektu, także TimedTrafficLights[] (Assembly = TM:PE).
                // Tablica nie ma SerializationInfo, więc SetObjectData nigdy by nie przyszło, rekord zostałby
                // „nierozwiązany” na zawsze, a ObjectManager.DoFixups (Mono) kręciłby się w nieskończoność.
                if (type != null && type.Assembly == tmpe && type.IsClass && !type.IsArray && !typeof(ISerializable).IsAssignableFrom(type))
                {
                    selector = this;
                    return sur;
                }
                if (nastepny != null) return nastepny.GetSurrogate(type, context, out selector);
                selector = null;
                return null;
            }
        }

        private sealed class Surogat : ISerializationSurrogate
        {
            private struct Odlozone { internal object Obiekt; internal FieldInfo Pole; internal object Wartosc; }
            private readonly List<Odlozone> odlozone = new List<Odlozone>();
            private const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            public void GetObjectData(object obj, SerializationInfo info, StreamingContext context) => throw new NotSupportedException();

            public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector selector)
            {
                var typ = obj.GetType();
                foreach (SerializationEntry e in info)
                {
                    var f = Pole(typ, e.Name);
                    if (f == null || f.IsNotSerialized) continue;
                    var v = e.Value;
                    var typPola = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType;
                    if (v == null || typPola.IsInstanceOfType(v)) { f.SetValue(obj, v); continue; }
                    if (Prosta(typPola) && Prosta(v.GetType())) { f.SetValue(obj, Przelicz(v, f.FieldType)); continue; }
                    odlozone.Add(new Odlozone { Obiekt = obj, Pole = f, Wartosc = v });
                }
                return obj;
            }

            // Pola zapisane jako "KlasaBazowa+pole" (pola klas bazowych) albo zwykła nazwa.
            private static FieldInfo Pole(Type typ, string nazwa)
            {
                int plus = nazwa.IndexOf('+');
                if (plus < 0) return typ.GetField(nazwa, I);
                string klasa = nazwa.Substring(0, plus), pole = nazwa.Substring(plus + 1);
                for (var b = typ.BaseType; b != null; b = b.BaseType)
                    if (b.Name == klasa) return b.GetField(pole, I);
                return null;
            }

            internal int Dokoncz()
            {
                foreach (var o in odlozone) o.Pole.SetValue(o.Obiekt, Przelicz(o.Wartosc, o.Pole.FieldType));
                return odlozone.Count;
            }

            private static bool Prosta(Type t) => t.IsPrimitive || t.IsEnum;

            // Stara wartość → typ pola przerobionego TM:PE (ushort → uint, także w tablicach, listach i kluczach słowników).
            internal static object Przelicz(object v, Type cel)
            {
                if (v == null || cel.IsInstanceOfType(v)) return v;
                var podst = Nullable.GetUnderlyingType(cel);
                if (podst != null) return Przelicz(v, podst); // bool? itp. – opakowana wartość pasuje do pola Nullable
                if (cel.IsEnum) return Enum.ToObject(cel, Convert.ToInt64(v));
                if (cel.IsPrimitive) return Convert.ChangeType(v.GetType().IsEnum ? Convert.ToInt64(v) : v, cel);
                if (cel.IsArray && v is Array tab)
                {
                    var el = cel.GetElementType();
                    var nowa = Array.CreateInstance(el, tab.Length);
                    for (int i = 0; i < tab.Length; i++) nowa.SetValue(Przelicz(tab.GetValue(i), el), i);
                    return nowa;
                }
                if (cel.IsGenericType)
                {
                    var def = cel.GetGenericTypeDefinition();
                    var arg = cel.GetGenericArguments();
                    if (def == typeof(List<>) && v is IEnumerable lista)
                    {
                        var nowa = (IList)Activator.CreateInstance(cel);
                        foreach (var x in lista) nowa.Add(Przelicz(x, arg[0]));
                        return nowa;
                    }
                    if (def == typeof(Dictionary<,>) && v is IDictionary slownik)
                    {
                        var nowy = (IDictionary)Activator.CreateInstance(cel);
                        foreach (DictionaryEntry x in slownik) nowy[Przelicz(x.Key, arg[0])] = Przelicz(x.Value, arg[1]);
                        return nowy;
                    }
                }
                throw new InvalidCastException("TM:PE zapis: nie umiem przeliczyć " + v.GetType() + " → " + cel);
            }
        }
    }
}
