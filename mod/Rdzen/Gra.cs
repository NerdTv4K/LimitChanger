using System.Collections.Generic;
using System.Linq;
using ColossalFramework;

namespace LimityBezGranic
{
    // Stan gry: czy łatka PatchLoadera (LimityBezGranic.Patch.ipatch) przerobiła numery obiektów ushort → uint.
    // Bez łatki numery są 16-bitowe i limity kończą się na 65 536; z łatką – Limit (262 144) dla budynków, sieci,
    // bloków stref i pojazdów. Sam ten mod też jest wtedy przerabiany (Array16 → Array32, ushort → uint).
    internal static class Gra
    {
        internal static readonly bool Przerobiona = Sprawdz();

        // Limit obiektów przy przerobionej grze (4 × 65 536). Przestrzeń uchwytów RenderManagera: 3 × Limit + 258.
        internal const uint LimitPrzerobionej = 262144u;

        // Znacznik zapisu: numery obiektów w pliku są 24-bitowe (ustawia go mod przy przerobionej grze; czyta ZapisId w łatce).
        internal const string Znacznik24 = "User/Limity Bez Granic/Numery 24 bit";

        private static bool Sprawdz()
        {
            var f = typeof(BuildingManager).GetField("m_buildings");
            return f != null && f.FieldType.Name == "Array32`1";
        }

        // Zapis zrobiony w pełnym trybie (numery 24-bitowe / tablice 262 144) nie może być czytany grą bez łatki – odczyt
        // pomyliłby dane. Zatrzymujemy wczytywanie wyjątkiem z czytelnym komunikatem (plik zapisu zostaje nietknięty).
        internal static void SprawdzZapis()
        {
            if (Przerobiona) return;
            var d = Singleton<SimulationManager>.instance.m_metaData?.m_modOverride;
            if (d == null) return;
            if (!PelnyZapis(d)) return;
            var tekst = Jezyk.T("blad_zapis_pelny");
            Log.Blad(tekst);
            throw new System.Exception(tekst);
        }

        private static bool PelnyZapis(Dictionary<string, bool> d)
        {
            if (d == null) return false;
            foreach (var kv in d)
                if (kv.Value && kv.Key.StartsWith("User/Limity Bez Granic/") && (kv.Key == Znacznik24 || kv.Key.EndsWith(" " + LimitPrzerobionej))) return true;
            return false;
        }

        // Prefiks LoadingManager.LoadLevel (tylko bez łatki): metadane zapisu czytamy zanim gra zacznie wczytywanie.
        // Zapis z pełnego trybu → komunikat w menu i wczytywanie się nie zaczyna (gra nie utyka na ekranie ładowania).
        internal static bool PrzedWczytaniemPoziomu(ColossalFramework.Packaging.Package.Asset asset, ref UnityEngine.Coroutine __result)
        {
            try
            {
                if (asset == null) return true;
                SimulationMetaData dane;
                using (var s = asset.GetStream())
                {
                    if (s == null) return true;
                    long poz = s.Position;
                    uint wersja = (uint)(s.ReadByte() << 24 | s.ReadByte() << 16 | s.ReadByte() << 8 | s.ReadByte());
                    s.Position = poz;
                    if (wersja < 139 || wersja > 121034) return true;
                    dane = ColossalFramework.IO.DataSerializer.Deserialize<SimulationMetaData>(s, ColossalFramework.IO.DataSerializer.Mode.File);
                }
                var znaczniki = dane?.m_modOverride == null ? "brak" :
                    string.Join(", ", dane.m_modOverride.Where(kv => kv.Key.StartsWith("User/Limity Bez Granic/")).Select(kv => kv.Key.Substring(23) + "=" + kv.Value).ToArray());
                Log.Info("Wczytywanie zapisu: znaczniki: " + (znaczniki.Length == 0 ? "brak" : znaczniki));
                // Zapis z powiększonym limitem, który gracz wyłączył w opcjach: gra wczytałaby obiekty ponad limit gry,
                // których potem nie obsługuje (ginęłyby albo psuły symulację). Mówimy, które limity włączyć.
                var brak = Wybor.BrakujaceDlaZapisu(dane?.m_modOverride);
                if (brak.Count > 0)
                {
                    var nazwy = brak.Select(k => "• " + Jezyk.T("wybor_" + k)).ToArray();
                    var info = Jezyk.T("blad_wybor", string.Join("\n", nazwy));
                    Log.Blad("Zapis wymaga wyłączonych limitów: " + string.Join(", ", brak.ToArray()));
                    NerdTVWspolne.Komunikat.Pokaz("Limit Changer", info);
                    __result = null;
                    return false;
                }
                if (Przerobiona || !PelnyZapis(dane?.m_modOverride)) return true;
                var tekst = Jezyk.T("blad_zapis_pelny");
                Log.Blad(tekst);
                NerdTVWspolne.Komunikat.Pokaz("Limit Changer", tekst);
                __result = null;
                return false;
            }
            catch (System.Exception e)
            {
                Log.Blad("Sprawdzanie zapisu przed wczytaniem: " + e.Message);
                return true;
            }
        }

        // Przy przerobionej grze nowe zapisy mają numery 24-bitowe – znacznik musi być w metadanych przed zapisem.
        internal static void UstawZnacznik24()
        {
            if (!Przerobiona) return;
            var dane = Singleton<SimulationManager>.instance.m_metaData;
            if (dane == null) return;
            lock (dane)
            {
                if (dane.m_modOverride == null) dane.m_modOverride = new Dictionary<string, bool>();
                dane.m_modOverride[Znacznik24] = true;
            }
        }
    }
}
