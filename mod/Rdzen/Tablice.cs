using System;
using HarmonyLib;

namespace LimityBezGranic
{
    // Bezpieczne powiększanie tablic gry z zachowaniem zajętych elementów i listy wolnych miejsc.
    internal static class Tablice
    {
        internal static Array16<T> Powieksz<T>(Array16<T> stara, uint rozmiar, Func<T, bool> zajety)
        {
            if (stara != null && stara.m_size >= rozmiar) return stara;
            var nowa = new Array16<T>(rozmiar);
            if (stara == null) return nowa;
            Array.Copy(stara.m_buffer, nowa.m_buffer, stara.m_buffer.Length);
            nowa.ClearUnused();
            // Zwalniamy od końca, żeby gra najpierw rozdawała najniższe wolne numery.
            for (uint i = rozmiar - 1; i >= 1; i--)
                if (i >= stara.m_size || !zajety(nowa.m_buffer[i]))
                    nowa.ReleaseItem((ushort)i);
            return nowa;
        }

        internal static Array32<T> Powieksz<T>(Array32<T> stara, uint rozmiar, Func<T, bool> zajety)
        {
            if (stara != null && stara.m_size >= rozmiar) return stara;
            var nowa = new Array32<T>(rozmiar);
            if (stara == null) return nowa;
            Array.Copy(stara.m_buffer, nowa.m_buffer, stara.m_buffer.Length);
            nowa.ClearUnused();
            for (uint i = rozmiar - 1; i >= 1; i--)
                if (i >= stara.m_size || !zajety(nowa.m_buffer[i]))
                    nowa.ReleaseItem(i);
            return nowa;
        }

        internal static ulong[] Powieksz(ulong[] stara, int rozmiar) => Powieksz(stara, rozmiar, 0UL);

        // Zwykła tablica: kopia starej zawartości, nowe miejsca wypełnione podaną wartością.
        internal static T[] Powieksz<T>(T[] stara, int rozmiar, T wypelnienie)
        {
            if (stara != null && stara.Length >= rozmiar) return stara;
            var nowa = new T[rozmiar];
            int od = stara?.Length ?? 0;
            if (stara != null) Array.Copy(stara, nowa, od);
            if (!Equals(wypelnienie, default(T)))
                for (int i = od; i < rozmiar; i++) nowa[i] = wypelnienie;
            return nowa;
        }

        // Pole (np. prywatne) obiektu: powiększa tablicę zapisaną w polu.
        internal static void PowiekszPole<T>(object obiekt, string pole, int rozmiar, T wypelnienie = default(T))
        {
            var t = Traverse.Create(obiekt).Field(pole);
            if (!t.FieldExists())
            {
                Log.Blad("Brak pola " + obiekt.GetType().Name + "." + pole);
                return;
            }
            t.SetValue(Powieksz(t.GetValue<T[]>(), rozmiar, wypelnienie));
        }

        // Pole z tablicą dowolnego typu elementu (np. ushort[] w grze bez łatki, uint[] w przerobionej).
        internal static void PowiekszPoleDowolne(object obiekt, string pole, int rozmiar, object wypelnienie = null)
        {
            var f = AccessTools.Field(obiekt.GetType(), pole);
            if (f == null || !f.FieldType.IsArray)
            {
                Log.Blad("Brak pola-tablicy " + obiekt.GetType().Name + "." + pole);
                return;
            }
            var stara = (Array)f.GetValue(obiekt);
            if (stara != null && stara.Length >= rozmiar) return;
            var nowa = Array.CreateInstance(f.FieldType.GetElementType(), rozmiar);
            int od = stara?.Length ?? 0;
            if (stara != null) Array.Copy(stara, nowa, od);
            if (wypelnienie != null)
            {
                var w = Convert.ChangeType(wypelnienie, f.FieldType.GetElementType());
                for (int i = od; i < rozmiar; i++) nowa.SetValue(w, i);
            }
            f.SetValue(obiekt, nowa);
        }

        // Wersja dla Array32 (przerobiona gra) – wołana zamiast wersji Array16 po przeróbce tego moda.
        internal static void Zarezerwuj<T>(Array32<T> tablica, uint numer)
        {
            if (tablica == null || numer >= tablica.m_size) return;
            var t = Traverse.Create(tablica);
            uint ile = t.Field("m_unusedCount").GetValue<uint>();
            var wolne = t.Field("m_unusedItems").GetValue<uint[]>();
            for (uint i = 0; i < ile; i++)
                if (wolne[i] == numer)
                {
                    Array.Copy(wolne, (int)i + 1, wolne, (int)i, (int)(ile - 1 - i));
                    t.Field("m_unusedCount").SetValue(ile - 1);
                    return;
                }
        }

        // Usuwa numer z listy wolnych, żeby gra nigdy go nie przydzieliła (65 535 zostawiamy jako zapas
        // na wypadek kodu, który traktuje ushort.MaxValue jako „brak”).
        internal static void Zarezerwuj<T>(Array16<T> tablica, ushort numer)
        {
            if (tablica == null || numer >= tablica.m_size) return;
            var t = Traverse.Create(tablica);
            uint ile = t.Field("m_unusedCount").GetValue<uint>();
            var wolne = t.Field("m_unusedItems").GetValue<ushort[]>();
            for (uint i = 0; i < ile; i++)
                if (wolne[i] == numer)
                {
                    // Z zachowaniem kolejności – gra nadal rozdaje najpierw najniższe wolne numery.
                    Array.Copy(wolne, (int)i + 1, wolne, (int)i, (int)(ile - 1 - i));
                    t.Field("m_unusedCount").SetValue(ile - 1);
                    return;
                }
        }
    }
}
