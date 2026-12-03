using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.IO;

namespace LimityBezGranic
{
    // Teksty interfejsu w kilku językach. Domyślnie język gry (gdy go nie mamy – angielski); wybór w opcjach moda
    // zapisany w LimityBezGranic_jezyk.txt w folderze danych gry.
    internal static class Jezyk
    {
        // Kody języków w kolejności listy w opcjach (0 = automatycznie).
        internal static readonly string[] Kody = { "auto", "en", "pl", "de", "fr", "es", "ru", "pt", "zh", "ko" };
        internal static readonly string[] Nazwy = { "Auto", "English", "Polski", "Deutsch", "Français", "Español", "Русский", "Português (BR)", "简体中文", "한국어" };

        private static string Plik => Path.Combine(DataLocation.localApplicationData, "LimityBezGranic_jezyk.txt");

        internal static string Wybrany
        {
            get
            {
                try { if (File.Exists(Plik)) { var k = File.ReadAllText(Plik).Trim(); if (Array.IndexOf(Kody, k) >= 0) return k; } }
                catch { }
                return "auto";
            }
            set { try { File.WriteAllText(Plik, value); } catch { } }
        }

        internal static string Aktualny
        {
            get
            {
                // Domyślnie język gry – ale tylko gdy gra SAMA już utworzyła LocaleManager (menu, rozgrywka).
                // Nigdy nie tworzymy go sami: wczesne LocaleManager.instance (lista modów przy starcie) przestawiało
                // graczowi język całej gry na angielski. Przed wczytaniem języka gry – angielski.
                var w = Wybrany;
                if (w != "auto") return w;
                try
                {
                    if (!ColossalFramework.Globalization.LocaleManager.exists) return "en";
                    var gra = ColossalFramework.Globalization.LocaleManager.instance.language ?? "en";
                    gra = gra.Length >= 2 ? gra.Substring(0, 2).ToLowerInvariant() : "en";
                    return Array.IndexOf(Kody, gra) > 0 ? gra : "en";
                }
                catch { return "en"; }
            }
        }

        // T("klucz", argumenty…) – tekst w aktualnym języku (brak tłumaczenia → angielski → klucz).
        internal static string T(string klucz, params object[] args)
        {
            string wzor = null;
            if (Teksty.TryGetValue(klucz, out var t))
            {
                int i = Array.IndexOf(Kody, Aktualny) - 1;
                if (i >= 0 && i < t.Length && !string.IsNullOrEmpty(t[i])) wzor = t[i];
                else wzor = t[0];
            }
            wzor = wzor ?? klucz;
            try { return args.Length > 0 ? string.Format(wzor, args) : wzor; } catch { return wzor; }
        }

        // Kolejność: en, pl, de, fr, es, ru, pt, zh.
        private static readonly Dictionary<string, string[]> Teksty = new Dictionary<string, string[]>
        {
            ["opis_moda"] = new[] {
                "Raises game limits (buildings, roads, vehicles, props, citizens, trees…). Limits window: Alt+L.",
                "Podnosi limity gry (budynki, drogi, pojazdy, obiekty dekoracyjne, mieszkańcy, drzewa…). Okno limitów: Alt+L.",
                "Erhöht die Spiellimits (Gebäude, Straßen, Fahrzeuge, Requisiten, Bürger, Bäume…). Limitfenster: Alt+L.",
                "Augmente les limites du jeu (bâtiments, routes, véhicules, accessoires, citoyens, arbres…). Fenêtre des limites : Alt+L.",
                "Aumenta los límites del juego (edificios, carreteras, vehículos, objetos decorativos, ciudadanos, árboles…). Ventana de límites: Alt+L.",
                "Повышает лимиты игры (здания, дороги, транспорт, объекты декора, жители, деревья…). Окно лимитов: Alt+L.",
                "Aumenta os limites do jogo (edifícios, vias, veículos, objetos decorativos, cidadãos, árvores…). Janela de limites: Alt+L.",
                "提高游戏上限（建筑、道路、车辆、道具、市民、树木……）。上限窗口：Alt+L。" },
            ["okno_tytul"] = new[] { "City limits", "Limity miasta", "Stadtlimits", "Limites de la ville", "Límites de la ciudad", "Лимиты города", "Limites da cidade", "城市上限" },
            ["sekcja_mieszkancy"] = new[] { "Citizens", "Mieszkańcy", "Bürger", "Citoyens", "Ciudadanos", "Жители", "Cidadãos", "市民" },
            ["sekcja_ruch"] = new[] { "Traffic", "Ruch", "Verkehr", "Trafic", "Tráfico", "Транспорт", "Tráfego", "交通" },
            ["sekcja_zabudowa"] = new[] { "Buildings & networks", "Zabudowa i sieci", "Gebäude & Netze", "Bâtiments et réseaux", "Edificios y redes", "Здания и сети", "Edifícios e redes", "建筑与路网" },
            ["sekcja_przyroda"] = new[] { "Nature & decoration", "Przyroda i dekoracje", "Natur & Dekoration", "Nature et décoration", "Naturaleza y decoración", "Природа и декор", "Natureza e decoração", "自然与装饰" },
            ["mieszkancy"] = new[] { "Citizens", "Mieszkańcy", "Bürger", "Citoyens", "Ciudadanos", "Жители", "Cidadãos", "市民" },
            ["jednostki"] = new[] { "Citizen units", "Jednostki mieszkańców", "Bürgereinheiten", "Unités de citoyens", "Unidades de ciudadanos", "Ячейки жителей", "Unidades de cidadãos", "市民单元" },
            ["postacie"] = new[] { "Moving citizens (incl. animals)", "Postacie w ruchu (ze zwierzętami)", "Bürger unterwegs (inkl. Tiere)", "Citoyens en déplacement (avec animaux)", "Ciudadanos en movimiento (con animales)", "Жители в пути (с животными)", "Cidadãos em movimento (com animais)", "移动中的市民（含动物）" },
            ["pojazdy"] = new[] { "Vehicles", "Pojazdy", "Fahrzeuge", "Véhicules", "Vehículos", "Транспорт", "Veículos", "车辆" },
            ["zaparkowane"] = new[] { "Parked vehicles", "Pojazdy zaparkowane", "Geparkte Fahrzeuge", "Véhicules garés", "Vehículos aparcados", "Припаркованный транспорт", "Veículos estacionados", "停放车辆" },
            ["sciezki"] = new[] { "Path units (pathfinding)", "Ścieżki (wyznaczanie tras)", "Pfadeinheiten (Routensuche)", "Unités de chemin (itinéraires)", "Unidades de ruta (búsqueda de rutas)", "Пути (поиск маршрутов)", "Unidades de caminho (rotas)", "寻路单元" },
            ["budynki"] = new[] { "Buildings", "Budynki", "Gebäude", "Bâtiments", "Edificios", "Здания", "Edifícios", "建筑" },
            ["odcinki"] = new[] { "Road & rail segments", "Odcinki dróg i torów", "Straßen- & Gleissegmente", "Segments de routes et voies", "Segmentos de vías", "Сегменты дорог и путей", "Segmentos de vias", "道路与轨道路段" },
            ["wezly"] = new[] { "Road & rail nodes", "Węzły dróg i torów", "Straßen- & Gleisknoten", "Nœuds de routes et voies", "Nodos de vías", "Узлы дорог и путей", "Nós de vias", "道路与轨道节点" },
            ["pasy"] = new[] { "Lanes", "Pasy ruchu", "Fahrspuren", "Voies", "Carriles", "Полосы", "Faixas", "车道" },
            ["bloki"] = new[] { "Zone blocks", "Bloki stref", "Zonenblöcke", "Blocs de zones", "Bloques de zonas", "Блоки зон", "Blocos de zonas", "分区块" },
            ["drzewa"] = new[] { "Trees", "Drzewa", "Bäume", "Arbres", "Árboles", "Деревья", "Árvores", "树木" },
            ["propy"] = new[] { "Props", "Obiekty dekoracyjne", "Requisiten", "Accessoires", "Objetos decorativos", "Объекты декора", "Objetos decorativos", "道具" },
            // {0} = limit gry, {1} = krotność
            ["limit_gry"] = new[] { "game: {0}  ·  now ×{1}", "w grze: {0}  ·  teraz ×{1}", "Spiel: {0}  ·  jetzt ×{1}", "jeu : {0}  ·  maintenant ×{1}", "juego: {0}  ·  ahora ×{1}", "в игре: {0}  ·  сейчас ×{1}", "jogo: {0}  ·  agora ×{1}", "原版：{0}  ·  现在 ×{1}" },
            ["limit_gry_bez"] = new[] { "game: {0}  ·  unchanged", "w grze: {0}  ·  bez zmian", "Spiel: {0}  ·  unverändert", "jeu : {0}  ·  inchangé", "juego: {0}  ·  sin cambios", "в игре: {0}  ·  без изменений", "jogo: {0}  ·  inalterado", "原版：{0}  ·  未改变" },
            // {0} = nazwa limitu, {1} = mod
            ["uwaga_mod"] = new[] {
                "{0}: unchanged – the enabled mod {1} uses arrays of the game's size.",
                "{0}: bez zmian – włączony mod {1} ma tablice o rozmiarze z gry.",
                "{0}: unverändert – die aktive Mod {1} nutzt Arrays in Spielgröße.",
                "{0} : inchangé – le mod actif {1} utilise des tableaux de taille d'origine.",
                "{0}: sin cambios – el mod activo {1} usa tablas del tamaño del juego.",
                "{0}: без изменений – включённый мод {1} использует массивы исходного размера.",
                "{0}: inalterado – o mod ativo {1} usa tabelas do tamanho do jogo.",
                "{0}：未改变 —— 已启用的模组 {1} 使用原版大小的数组。" },
            ["uwaga_drzewa"] = new[] {
                "Trees: unchanged – the tree limit is handled by the enabled mod {0}.",
                "Drzewa: bez zmian – limit drzew obsługuje włączony mod {0}.",
                "Bäume: unverändert – das Baumlimit übernimmt die aktive Mod {0}.",
                "Arbres : inchangé – la limite d'arbres est gérée par le mod actif {0}.",
                "Árboles: sin cambios – el límite de árboles lo gestiona el mod activo {0}.",
                "Деревья: без изменений – лимитом деревьев управляет включённый мод {0}.",
                "Árvores: inalterado – o limite de árvores é controlado pelo mod ativo {0}.",
                "树木：未改变 —— 树木上限由已启用的模组 {0} 管理。" },
            // Okno powitalne i ta sama informacja w opcjach moda (kolejność: en, pl, de, fr, es, ru, pt, zh, ko).
            ["powitanie_tytul"] = new[] { "Limit Changer – important info", "Limit Changer – ważna informacja", "Limit Changer – wichtige Info",
                "Limit Changer – information importante", "Limit Changer – información importante", "Limit Changer – важная информация",
                "Limit Changer – informação importante", "Limit Changer – 重要信息", "Limit Changer – 중요 안내" },
            ["aktualizacja_tytul"] = new[] { "Limit Changer updated to {0}", "Limit Changer zaktualizowany do {0}", "Limit Changer auf {0} aktualisiert",
                "Limit Changer mis à jour en {0}", "Limit Changer actualizado a {0}", "Limit Changer обновлён до {0}",
                "Limit Changer atualizado para {0}", "Limit Changer 已更新到 {0}", "Limit Changer {0}(으)로 업데이트됨" },
            ["aktualizacja_co"] = new[] { "What's new:", "Co poprawiono:", "Was ist neu:", "Nouveautés :", "Novedades:", "Что нового:", "Novidades:", "更新内容：", "변경 사항:" },
            // Lista zmian bieżącej wersji (przy każdym wydaniu podmień treść).
            ["zmiany"] = new[] {
                "• With Node Controller / Stops & Stations: segments and nodes now always use the raised limit in full mode – fixes \"Array index is out of range\" in TM:PE (CalculateCorners, priority signs) and Hide Crosswalks.\n• Fixed props being changed/scattered all over the map: old Extended Managers Library data was read again on every load – now it is read only once and removed from the save.\n• Adaptive Networks: fixed errors while building roads and \"Assertion failed: expected 1048576 > 4294967295\" when loading. Adaptive Networks data saved with the old sizes is now read correctly.\n• Real Time: fixed the error after loading a city (\"RealTime.dll has caused an error\") – Real Time works in full mode again.\n• TM:PE, Adaptive Networks and other mods: their \"changed roads\" bitmaps now follow the raised limits.\n• Fixed: some mods (e.g. Network Skins) switched the game language to English at startup – the language chosen in Options is now restored.",
                "• Z Node Controller / Stops & Stations: odcinki i węzły w pełnym trybie zawsze mają podniesiony limit – naprawia „Array index is out of range” w TM:PE (CalculateCorners, znaki pierwszeństwa) i Hide Crosswalks.\n• Naprawione propy zmieniane/rozrzucane po mapie: stare dane Extended Managers Library były wczytywane przy każdym wczytaniu – teraz tylko raz i są usuwane z zapisu.\n• Adaptive Networks: naprawione błędy przy budowie dróg i „Assertion failed: expected 1048576 > 4294967295” przy wczytaniu. Dane Adaptive Networks zapisane w starych rozmiarach są teraz poprawnie odczytywane.\n• Real Time: naprawiony błąd po wczytaniu miasta („RealTime.dll has caused an error”) – Real Time znów działa w pełnym trybie.\n• TM:PE, Adaptive Networks i inne mody: ich mapy „zmienionych dróg” dopasowują się do podniesionych limitów.\n• Naprawione: niektóre mody (np. Network Skins) przestawiały przy starcie język gry na angielski – teraz przywracany jest język wybrany w opcjach.",
                "• Mit Node Controller / Stops & Stations: Segmente und Knoten nutzen im Vollmodus immer das erhöhte Limit – behebt „Array index is out of range“ in TM:PE (CalculateCorners, Vorfahrtsschilder) und Hide Crosswalks.\n• Behoben: Props wurden auf der Karte verändert/verstreut – alte Extended-Managers-Library-Daten wurden bei jedem Laden erneut gelesen; jetzt nur einmal, danach werden sie aus dem Spielstand entfernt.\n• Adaptive Networks: Fehler beim Straßenbau und „Assertion failed: expected 1048576 > 4294967295“ beim Laden behoben. Mit alten Größen gespeicherte Adaptive-Networks-Daten werden jetzt korrekt gelesen.\n• Real Time: Fehler nach dem Laden einer Stadt („RealTime.dll has caused an error“) behoben – Real Time funktioniert im Vollmodus wieder.\n• TM:PE, Adaptive Networks und andere Mods: ihre Bitmaps „geänderter Straßen“ folgen jetzt den erhöhten Limits.\n• Behoben: Manche Mods (z. B. Network Skins) stellten die Spielsprache beim Start auf Englisch – die in den Optionen gewählte Sprache wird jetzt wiederhergestellt.",
                "• Avec Node Controller / Stops & Stations : les segments et nœuds utilisent toujours la limite augmentée en mode complet – corrige « Array index is out of range » dans TM:PE (CalculateCorners, panneaux de priorité) et Hide Crosswalks.\n• Corrigé : props modifiés/éparpillés sur la carte – les anciennes données d'Extended Managers Library étaient relues à chaque chargement ; désormais lues une seule fois puis retirées de la sauvegarde.\n• Adaptive Networks : corrigé les erreurs lors de la construction de routes et « Assertion failed: expected 1048576 > 4294967295 » au chargement. Les données Adaptive Networks enregistrées avec les anciennes tailles sont maintenant lues correctement.\n• Real Time : corrigé l'erreur après le chargement d'une ville (« RealTime.dll has caused an error ») – Real Time fonctionne de nouveau en mode complet.\n• TM:PE, Adaptive Networks et autres mods : leurs cartes de « routes modifiées » suivent désormais les limites relevées.\n• Corrigé : certains mods (p. ex. Network Skins) passaient la langue du jeu en anglais au démarrage – la langue choisie dans les options est désormais rétablie.",
                "• Con Node Controller / Stops & Stations: segmentos y nodos usan siempre el límite ampliado en modo completo – corrige «Array index is out of range» en TM:PE (CalculateCorners, señales de prioridad) y Hide Crosswalks.\n• Corregido: props cambiados/esparcidos por el mapa – los datos antiguos de Extended Managers Library se volvían a leer en cada carga; ahora solo una vez y se eliminan de la partida.\n• Adaptive Networks: corregidos los errores al construir carreteras y «Assertion failed: expected 1048576 > 4294967295» al cargar. Los datos de Adaptive Networks guardados con los tamaños antiguos ahora se leen correctamente.\n• Real Time: corregido el error tras cargar una ciudad («RealTime.dll has caused an error»); Real Time vuelve a funcionar en modo completo.\n• TM:PE, Adaptive Networks y otros mods: sus mapas de «carreteras cambiadas» siguen ahora los límites aumentados.\n• Corregido: algunos mods (p. ej. Network Skins) cambiaban el idioma del juego a inglés al iniciar; ahora se restaura el idioma elegido en Opciones.",
                "• С Node Controller / Stops & Stations: сегменты и узлы в полном режиме всегда используют повышенный лимит – исправляет «Array index is out of range» в TM:PE (CalculateCorners, знаки приоритета) и Hide Crosswalks.\n• Исправлено: пропы менялись/разбрасывались по карте – старые данные Extended Managers Library читались при каждой загрузке; теперь один раз и удаляются из сохранения.\n• Adaptive Networks: исправлены ошибки при строительстве дорог и «Assertion failed: expected 1048576 > 4294967295» при загрузке. Данные Adaptive Networks, сохранённые со старыми размерами, теперь читаются правильно.\n• Real Time: исправлена ошибка после загрузки города («RealTime.dll has caused an error») – Real Time снова работает в полном режиме.\n• TM:PE, Adaptive Networks и другие моды: их карты «изменённых дорог» теперь соответствуют повышенным лимитам.\n• Исправлено: некоторые моды (например, Network Skins) при запуске переключали язык игры на английский – теперь восстанавливается язык, выбранный в настройках.",
                "• Com Node Controller / Stops & Stations: segmentos e nós usam sempre o limite aumentado no modo completo – corrige \"Array index is out of range\" no TM:PE (CalculateCorners, placas de prioridade) e Hide Crosswalks.\n• Corrigido: props alterados/espalhados pelo mapa – os dados antigos do Extended Managers Library eram relidos a cada carregamento; agora só uma vez e são removidos do save.\n• Adaptive Networks: corrigidos os erros ao construir estradas e \"Assertion failed: expected 1048576 > 4294967295\" ao carregar. Os dados do Adaptive Networks salvos com os tamanhos antigos agora são lidos corretamente.\n• Real Time: corrigido o erro após carregar uma cidade (\"RealTime.dll has caused an error\") – o Real Time volta a funcionar no modo completo.\n• TM:PE, Adaptive Networks e outros mods: seus mapas de \"estradas alteradas\" agora acompanham os limites aumentados.\n• Corrigido: alguns mods (ex.: Network Skins) mudavam o idioma do jogo para inglês ao iniciar – agora o idioma escolhido nas opções é restaurado.",
                "• 使用 Node Controller / Stops & Stations 时：完整模式下路段和节点始终使用提高后的上限——修复 TM:PE（CalculateCorners、优先标志）和 Hide Crosswalks 中的 “Array index is out of range”。\n• 已修复：道具在地图上被更改/散落——旧的 Extended Managers Library 数据每次加载都会被重新读取；现在只读取一次并从存档中移除。\n• Adaptive Networks：修复了修建道路时的错误以及加载时的 “Assertion failed: expected 1048576 > 4294967295”。以旧尺寸保存的 Adaptive Networks 数据现在可以正确读取。\n• Real Time：修复了加载城市后的错误（“RealTime.dll has caused an error”）——Real Time 在完整模式下重新可用。\n• TM:PE、Adaptive Networks 等模组：其“已更改道路”位图现在跟随提高后的上限。\n• 已修复：部分模组（如 Network Skins）在启动时将游戏语言切换为英语——现在会恢复选项中选择的语言。",
                "• Node Controller / Stops & Stations 사용 시: 전체 모드에서 세그먼트와 노드가 항상 높아진 한도를 사용합니다 – TM:PE(CalculateCorners, 우선 표지판)와 Hide Crosswalks의 \"Array index is out of range\" 수정.\n• 수정: 맵 곳곳에서 프롭이 바뀌거나 흩어지던 문제 – 이전 Extended Managers Library 데이터를 불러올 때마다 다시 읽었습니다. 이제 한 번만 읽고 저장에서 제거합니다.\n• Adaptive Networks: 도로 건설 시 오류와 불러오기 시 \"Assertion failed: expected 1048576 > 4294967295\" 수정. 이전 크기로 저장된 Adaptive Networks 데이터를 이제 올바르게 읽습니다.\n• Real Time: 도시를 불러온 후 발생하던 오류(\"RealTime.dll has caused an error\") 수정 – 전체 모드에서 Real Time이 다시 작동합니다.\n• TM:PE, Adaptive Networks 및 기타 모드: \"변경된 도로\" 비트맵이 이제 높아진 한도를 따릅니다.\n• 수정: 일부 모드(예: Network Skins)가 시작 시 게임 언어를 영어로 바꾸던 문제 – 이제 옵션에서 선택한 언어로 복원됩니다." },
            ["powitanie_1"] = new[] {
                "Full mode raises the limits by changing object IDs in the game from 16-bit to 32-bit. Limit Changer automatically adapts your other mods that use these IDs when the game starts. Your mod files are never changed permanently – the originals come back when full mode is turned off.",
                "Pełny tryb podnosi limity, zmieniając numery obiektów w grze z 16-bitowych na 32-bitowe. Inne mody, które z nich korzystają, Limit Changer dostosowuje automatycznie przy starcie gry. Twoje pliki modów nie są zmieniane na stałe – oryginały wracają po wyłączeniu pełnego trybu.",
                "Der volle Modus erhöht die Limits, indem er Objekt-IDs im Spiel von 16 auf 32 Bit umstellt. Limit Changer passt deine anderen Mods, die diese IDs nutzen, beim Spielstart automatisch an. Deine Mod-Dateien werden nie dauerhaft verändert – die Originale kehren zurück, wenn der volle Modus ausgeschaltet wird.",
                "Le mode complet augmente les limites en passant les identifiants d'objets du jeu de 16 à 32 bits. Limit Changer adapte automatiquement au démarrage tes autres mods qui utilisent ces identifiants. Tes fichiers de mods ne sont jamais modifiés définitivement – les originaux reviennent quand le mode complet est désactivé.",
                "El modo completo aumenta los límites cambiando los ID de objetos del juego de 16 a 32 bits. Limit Changer adapta automáticamente al iniciar el juego tus otros mods que usan estos ID. Tus archivos de mods nunca se cambian de forma permanente: los originales vuelven al desactivar el modo completo.",
                "Полный режим поднимает лимиты, переводя номера объектов в игре с 16 на 32 бита. Limit Changer автоматически адаптирует другие моды, использующие эти номера, при запуске игры. Файлы модов не меняются навсегда – оригиналы возвращаются, когда полный режим выключен.",
                "O modo completo aumenta os limites mudando os IDs de objetos do jogo de 16 para 32 bits. O Limit Changer adapta automaticamente, ao iniciar o jogo, seus outros mods que usam esses IDs. Seus arquivos de mods nunca são alterados permanentemente – os originais voltam quando o modo completo é desligado.",
                "完整模式通过把游戏中的对象编号从 16 位改为 32 位来提高上限。Limit Changer 会在游戏启动时自动适配使用这些编号的其他模组。你的模组文件不会被永久修改——关闭完整模式后会恢复原文件。",
                "전체 모드는 게임의 오브젝트 번호를 16비트에서 32비트로 바꿔 한도를 높입니다. Limit Changer는 게임 시작 시 이 번호를 쓰는 다른 모드를 자동으로 맞춥니다. 모드 파일은 영구적으로 바뀌지 않으며, 전체 모드를 끄면 원본이 복원됩니다." },
            ["powitanie_2"] = new[] {
                "Some older mods can't be adapted automatically. If a mod doesn't work with full mode, tell us on Discord – we fix Limit Changer so it works with other mods, not the other way around.",
                "Niektórych starszych modów nie da się dostosować automatycznie. Jeśli jakiś mod nie działa z pełnym trybem, napisz do nas na Discordzie – to my dostosowujemy Limit Changer do innych modów, a nie odwrotnie.",
                "Einige ältere Mods lassen sich nicht automatisch anpassen. Wenn ein Mod im vollen Modus nicht funktioniert, sag uns auf Discord Bescheid – wir passen Limit Changer an andere Mods an, nicht umgekehrt.",
                "Certains anciens mods ne peuvent pas être adaptés automatiquement. Si un mod ne marche pas avec le mode complet, dis-le-nous sur Discord – c'est Limit Changer que nous adaptons aux autres mods, pas l'inverse.",
                "Algunos mods antiguos no se pueden adaptar automáticamente. Si un mod no funciona con el modo completo, avísanos en Discord: adaptamos Limit Changer a los demás mods, no al revés.",
                "Некоторые старые моды нельзя адаптировать автоматически. Если мод не работает с полным режимом, напишите нам в Discord – мы подстраиваем Limit Changer под другие моды, а не наоборот.",
                "Alguns mods antigos não podem ser adaptados automaticamente. Se um mod não funcionar com o modo completo, avise-nos no Discord – nós ajustamos o Limit Changer aos outros mods, e não o contrário.",
                "部分旧模组无法自动适配。如果某个模组在完整模式下无法运行，请在 Discord 告诉我们——我们会调整 Limit Changer 去适配其他模组，而不是反过来。",
                "일부 오래된 모드는 자동으로 맞출 수 없습니다. 어떤 모드가 전체 모드에서 작동하지 않으면 Discord로 알려 주세요. 다른 모드를 바꾸지 않고 Limit Changer를 맞춥니다." },
            ["powitanie_3"] = new[] { "Open the limits window in game with Alt+L.", "Okno limitów otworzysz w grze klawiszami Alt+L.",
                "Das Limit-Fenster öffnest du im Spiel mit Alt+L.", "Ouvre la fenêtre des limites en jeu avec Alt+L.", "Abre la ventana de límites en el juego con Alt+L.",
                "Окно лимитов открывается в игре клавишами Alt+L.", "Abra a janela de limites no jogo com Alt+L.", "游戏中按 Alt+L 打开上限窗口。", "게임에서 Alt+L로 한도 창을 엽니다." },
            ["powitanie_discord"] = new[] { "Discord" },
            ["powitanie_nie_pokazuj"] = new[] { "Don't show again", "Nie pokazuj więcej", "Nicht mehr zeigen", "Ne plus afficher", "No volver a mostrar",
                "Больше не показывать", "Não mostrar novamente", "不再显示", "다시 보지 않기" },
            ["powitanie_pozniej"] = new[] { "Remind me later", "Przypomnij później", "Später erinnern", "Me le rappeler plus tard", "Recordármelo más tarde",
                "Напомнить позже", "Lembrar depois", "稍后提醒", "나중에 알림" },
            ["uwaga_drzewa_stoi"] = new[] {
                "Warning: {0} handles the tree limit but has NOT raised it – it is still {1}. Disable {0} and restart the game – Limit Changer will then raise the tree limit to 2 097 152.",
                "Uwaga: {0} obsługuje limit drzew, ale go NIE podniósł – nadal wynosi {1}. Wyłącz {0} i uruchom grę ponownie – wtedy Limit Changer podniesie limit drzew do 2 097 152.",
                "Achtung: {0} übernimmt das Baumlimit, hat es aber NICHT erhöht – es liegt weiter bei {1}. Deaktiviere {0} und starte das Spiel neu – dann erhöht Limit Changer das Baumlimit auf 2 097 152.",
                "Attention : {0} gère la limite d'arbres mais ne l'a PAS augmentée – elle reste à {1}. Désactivez {0} et relancez le jeu – Limit Changer portera alors la limite à 2 097 152.",
                "Atención: {0} gestiona el límite de árboles pero NO lo ha aumentado – sigue en {1}. Desactiva {0} y reinicia el juego – Limit Changer subirá el límite a 2 097 152.",
                "Внимание: {0} управляет лимитом деревьев, но НЕ повысил его – он по-прежнему {1}. Отключите {0} и перезапустите игру – тогда Limit Changer поднимет лимит до 2 097 152.",
                "Atenção: {0} controla o limite de árvores, mas NÃO o aumentou – continua em {1}. Desative {0} e reinicie o jogo – o Limit Changer aumentará o limite para 2 097 152.",
                "注意：{0} 接管了树木上限，但没有提高它 —— 仍为 {1}。请禁用 {0} 并重新启动游戏，Limit Changer 会将树木上限提高到 2 097 152。" },
            ["uwaga_pelny"] = new[] {
                "Full mode is off – buildings, roads, nodes, zone blocks, vehicles, props and moving citizens stop at 65 536. Enable full mode in the mod options (requires PatchLoader).",
                "Pełny tryb wyłączony – budynki, drogi, węzły, bloki stref, pojazdy, obiekty dekoracyjne i postacie w ruchu kończą się na 65 536. Pełny tryb włączysz w opcjach moda (wymaga PatchLoader).",
                "Vollmodus aus – Gebäude, Straßen, Knoten, Zonenblöcke, Fahrzeuge, Requisiten und Bürger unterwegs enden bei 65 536. Vollmodus in den Mod-Optionen aktivieren (benötigt PatchLoader).",
                "Mode complet désactivé – bâtiments, routes, nœuds, blocs de zones, véhicules, accessoires et citoyens en déplacement s'arrêtent à 65 536. Activez le mode complet dans les options du mod (PatchLoader requis).",
                "Modo completo desactivado – edificios, vías, nodos, bloques de zonas, vehículos, objetos decorativos y ciudadanos en movimiento llegan a 65 536. Activa el modo completo en las opciones del mod (requiere PatchLoader).",
                "Полный режим выключен – здания, дороги, узлы, блоки зон, транспорт, объекты декора и жители в пути ограничены 65 536. Включите полный режим в настройках мода (нужен PatchLoader).",
                "Modo completo desligado – edifícios, vias, nós, blocos de zonas, veículos, objetos decorativos e cidadãos em movimento param em 65 536. Ative o modo completo nas opções do mod (requer PatchLoader).",
                "完整模式已关闭 —— 建筑、道路、节点、分区块、车辆、道具和移动中的市民上限为 65 536。请在模组选项中启用完整模式（需要 PatchLoader）。" },
            ["restart_wlaczony"] = new[] {
                "Full mode is enabled.\n\nRESTART THE GAME now (quit to desktop and start it again) – the higher limits start working only after a restart. Cities saved in full mode open only after that restart.",
                "Pełny tryb jest włączony.\n\nURUCHOM GRĘ PONOWNIE (wyjdź do pulpitu i uruchom ją jeszcze raz) – wyższe limity zaczną działać dopiero po restarcie. Miasta zapisane w pełnym trybie otworzysz dopiero po tym restarcie.",
                "Der Vollmodus ist aktiviert.\n\nSTARTE DAS SPIEL NEU (zum Desktop beenden und erneut starten) – die höheren Limits wirken erst nach einem Neustart. Im Vollmodus gespeicherte Städte lassen sich erst danach öffnen.",
                "Le mode complet est activé.\n\nREDÉMARREZ LE JEU (quittez vers le bureau puis relancez-le) – les limites plus élevées ne fonctionnent qu'après un redémarrage. Les villes sauvegardées en mode complet ne s'ouvrent qu'après ce redémarrage.",
                "El modo completo está activado.\n\nREINICIA EL JUEGO (sal al escritorio y vuelve a iniciarlo): los límites más altos solo funcionan tras reiniciar. Las ciudades guardadas en modo completo solo se abren después de ese reinicio.",
                "Полный режим включён.\n\nПЕРЕЗАПУСТИТЕ ИГРУ (выйдите на рабочий стол и запустите снова) – повышенные лимиты заработают только после перезапуска. Города, сохранённые в полном режиме, откроются только после него.",
                "O modo completo está ativado.\n\nREINICIE O JOGO (saia para a área de trabalho e inicie de novo) – os limites maiores só funcionam após reiniciar. Cidades salvas no modo completo só abrem depois desse reinício.",
                "完整模式已启用。\n\n请立即重启游戏（退出到桌面后重新启动）—— 更高的上限只有在重启后才会生效。以完整模式保存的城市也只能在重启后打开。" },
            ["restart_wylaczony"] = new[] {
                "Full mode is disabled. The original files of your other mods have been restored.\n\nRESTART THE GAME now (quit to desktop and start it again) for the change to take effect.",
                "Pełny tryb jest wyłączony. Oryginalne pliki Twoich innych modów zostały przywrócone.\n\nURUCHOM GRĘ PONOWNIE (wyjdź do pulpitu i uruchom ją jeszcze raz), żeby zmiana zadziałała.",
                "Der Vollmodus ist deaktiviert. Die Originaldateien deiner anderen Mods wurden wiederhergestellt.\n\nSTARTE DAS SPIEL NEU (zum Desktop beenden und erneut starten), damit die Änderung wirkt.",
                "Le mode complet est désactivé. Les fichiers d'origine de vos autres mods ont été restaurés.\n\nREDÉMARREZ LE JEU (quittez vers le bureau puis relancez-le) pour appliquer le changement.",
                "El modo completo está desactivado. Se restauraron los archivos originales de tus otros mods.\n\nREINICIA EL JUEGO (sal al escritorio y vuelve a iniciarlo) para aplicar el cambio.",
                "Полный режим выключен. Исходные файлы ваших других модов восстановлены.\n\nПЕРЕЗАПУСТИТЕ ИГРУ (выйдите на рабочий стол и запустите снова), чтобы изменение вступило в силу.",
                "O modo completo está desativado. Os arquivos originais dos seus outros mods foram restaurados.\n\nREINICIE O JOGO (saia para a área de trabalho e inicie de novo) para aplicar a mudança.",
                "完整模式已关闭。你其他模组的原始文件已恢复。\n\n请立即重启游戏（退出到桌面后重新启动）以使更改生效。" },
            ["uwaga_propy_eml"] = new[] {
                "Props: {0} props from the Extended Managers Library save did not fit in the limit – do not save over this city, back it up first.",
                "Obiekty dekoracyjne: {0} obiektów z zapisu Extended Managers Library nie zmieściło się w limicie – nie nadpisuj tego zapisu, zrób kopię.",
                "Requisiten: {0} Requisiten aus dem Extended-Managers-Library-Spielstand passten nicht ins Limit – nicht überschreiben, erst sichern.",
                "Accessoires : {0} accessoires de la sauvegarde Extended Managers Library ne tiennent pas dans la limite – n'écrase pas cette sauvegarde, fais une copie.",
                "Objetos: {0} objetos de la partida de Extended Managers Library no cabían en el límite – no sobrescribas esta partida, haz una copia.",
                "Объекты: {0} объектов из сохранения Extended Managers Library не поместились в лимит – не перезаписывайте сохранение, сделайте копию.",
                "Objetos: {0} objetos do save do Extended Managers Library não couberam no limite – não sobrescreva este save, faça uma cópia.",
                "道具：Extended Managers Library 存档中有 {0} 个道具超出上限 – 请勿覆盖此存档，先备份。",
                "소품: Extended Managers Library 저장의 소품 {0}개가 한도에 들어가지 않았습니다 – 이 저장을 덮어쓰지 말고 먼저 백업하세요." },
            ["uwaga_propy"] = new[] {
                "Props: unchanged – the prop limit is handled by the enabled mod {0}.",
                "Obiekty dekoracyjne: bez zmian – ich limit obsługuje włączony mod {0}.",
                "Requisiten: unverändert – das Requisitenlimit übernimmt die aktive Mod {0}.",
                "Accessoires : inchangé – la limite d'accessoires est gérée par le mod actif {0}.",
                "Objetos decorativos: sin cambios – su límite lo gestiona el mod activo {0}.",
                "Объекты декора: без изменений – их лимитом управляет включённый мод {0}.",
                "Objetos decorativos: inalterado – o limite é controlado pelo mod ativo {0}.",
                "道具：未改变 —— 道具上限由已启用的模组 {0} 管理。" },
            ["blad_zapis_pelny"] = new[] {
                "Limit Changer: this city was saved in full mode (limits 262 144). It can only be opened with full mode active (PatchLoader + full mode enabled in the mod options, then restart the game). Loading stopped – the save file was not changed.",
                "Limit Changer: to miasto zapisano w pełnym trybie (limity 262 144). Otworzysz je tylko przy aktywnym pełnym trybie (PatchLoader + pełny tryb w opcjach moda, potem restart gry). Wczytywanie przerwane – plik zapisu nie został zmieniony.",
                "Limit Changer: Diese Stadt wurde im Vollmodus gespeichert (Limits 262 144). Sie lässt sich nur mit aktivem Vollmodus öffnen (PatchLoader + Vollmodus in den Mod-Optionen, dann Spiel neu starten). Laden abgebrochen – der Spielstand wurde nicht verändert.",
                "Limit Changer : cette ville a été sauvegardée en mode complet (limites 262 144). Elle ne s'ouvre qu'avec le mode complet actif (PatchLoader + mode complet dans les options du mod, puis redémarrer le jeu). Chargement arrêté – la sauvegarde n'a pas été modifiée.",
                "Limit Changer: esta ciudad se guardó en modo completo (límites 262 144). Solo se abre con el modo completo activo (PatchLoader + modo completo en las opciones del mod, luego reinicia el juego). Carga detenida – la partida guardada no se modificó.",
                "Limit Changer: этот город сохранён в полном режиме (лимиты 262 144). Его можно открыть только при активном полном режиме (PatchLoader + полный режим в настройках мода, затем перезапуск игры). Загрузка остановлена – файл сохранения не изменён.",
                "Limit Changer: esta cidade foi salva no modo completo (limites 262 144). Só abre com o modo completo ativo (PatchLoader + modo completo nas opções do mod, depois reinicie o jogo). Carregamento interrompido – o arquivo salvo não foi alterado.",
                "Limit Changer：此城市以完整模式保存（上限 262 144），只能在完整模式启用时打开（PatchLoader + 在模组选项中启用完整模式，然后重启游戏）。已停止加载 —— 存档文件未被修改。" },
            ["zgoda_tytul"] = new[] { "Limit Changer – full mode", "Limit Changer – pełny tryb", "Limit Changer – Vollmodus", "Limit Changer – mode complet", "Limit Changer – modo completo", "Limit Changer – полный режим", "Limit Changer – modo completo", "Limit Changer —— 完整模式" },
            ["zgoda_opis"] = new[] {
                "Full mode raises the limits of buildings, roads, nodes, zone blocks, vehicles and props to 262 144 (4× more than without it).\n\nIt requires the PatchLoader mod. On every game start it changes the game code in memory and REPLACES the DLL files of other mods with converted versions (originals are kept next to them as *.dll.lbg_oryginal and are restored when full mode is turned off in the mod options). Cities saved in full mode can only be opened in full mode.\n\nEnable full mode? It takes effect after restarting the game.",
                "Pełny tryb podnosi limity budynków, dróg, węzłów, bloków stref, pojazdów i obiektów dekoracyjnych do 262 144 (4× więcej niż bez niego).\n\nWymaga moda PatchLoader. Przy każdym starcie gry zmienia w pamięci kod gry oraz PODMIENIA pliki DLL innych modów na przerobione wersje (oryginały zostają obok jako *.dll.lbg_oryginal i wracają po wyłączeniu pełnego trybu w opcjach moda). Miasta zapisane w pełnym trybie otworzysz tylko w pełnym trybie.\n\nWłączyć pełny tryb? Zadziała po ponownym uruchomieniu gry.",
                "Der Vollmodus erhöht die Limits für Gebäude, Straßen, Knoten, Zonenblöcke, Fahrzeuge und Requisiten auf 262 144 (4× mehr als ohne).\n\nBenötigt die Mod PatchLoader. Bei jedem Spielstart ändert er den Spielcode im Speicher und ERSETZT die DLL-Dateien anderer Mods durch umgewandelte Versionen (Originale bleiben daneben als *.dll.lbg_oryginal und werden beim Ausschalten des Vollmodus in den Mod-Optionen wiederhergestellt). Im Vollmodus gespeicherte Städte lassen sich nur im Vollmodus öffnen.\n\nVollmodus aktivieren? Wirkt nach einem Neustart des Spiels.",
                "Le mode complet porte les limites des bâtiments, routes, nœuds, blocs de zones, véhicules et accessoires à 262 144 (4× plus que sans).\n\nIl nécessite le mod PatchLoader. À chaque lancement, il modifie le code du jeu en mémoire et REMPLACE les fichiers DLL des autres mods par des versions converties (les originaux restent à côté en *.dll.lbg_oryginal et sont restaurés quand vous désactivez le mode complet dans les options du mod). Les villes sauvegardées en mode complet ne s'ouvrent qu'en mode complet.\n\nActiver le mode complet ? Effectif après redémarrage du jeu.",
                "El modo completo sube los límites de edificios, vías, nodos, bloques de zonas, vehículos y objetos decorativos a 262 144 (4× más que sin él).\n\nRequiere el mod PatchLoader. En cada inicio del juego cambia el código del juego en memoria y SUSTITUYE los archivos DLL de otros mods por versiones convertidas (los originales quedan al lado como *.dll.lbg_oryginal y se restauran al desactivar el modo completo en las opciones del mod). Las ciudades guardadas en modo completo solo se abren en modo completo.\n\n¿Activar el modo completo? Funcionará tras reiniciar el juego.",
                "Полный режим поднимает лимиты зданий, дорог, узлов, блоков зон, транспорта и объектов декора до 262 144 (в 4 раза больше).\n\nНужен мод PatchLoader. При каждом запуске игры он меняет код игры в памяти и ЗАМЕНЯЕТ DLL-файлы других модов на переделанные версии (оригиналы остаются рядом как *.dll.lbg_oryginal и возвращаются при выключении полного режима в настройках мода). Города, сохранённые в полном режиме, открываются только в полном режиме.\n\nВключить полный режим? Сработает после перезапуска игры.",
                "O modo completo aumenta os limites de edifícios, vias, nós, blocos de zonas, veículos e objetos decorativos para 262 144 (4× mais do que sem ele).\n\nRequer o mod PatchLoader. A cada início do jogo altera o código do jogo na memória e SUBSTITUI os arquivos DLL de outros mods por versões convertidas (os originais ficam ao lado como *.dll.lbg_oryginal e são restaurados ao desligar o modo completo nas opções do mod). Cidades salvas no modo completo só abrem no modo completo.\n\nAtivar o modo completo? Funciona após reiniciar o jogo.",
                "完整模式将建筑、道路、节点、分区块、车辆和道具的上限提高到 262 144（是原来的 4 倍）。\n\n需要 PatchLoader 模组。每次启动游戏时，它会在内存中修改游戏代码，并将其他模组的 DLL 文件替换为转换后的版本（原文件以 *.dll.lbg_oryginal 保留在旁边，在模组选项中关闭完整模式后会恢复）。在完整模式下保存的城市只能在完整模式下打开。\n\n启用完整模式？重启游戏后生效。" },
            ["opcje_grupa"] = new[] { "Full mode (limits 262 144, requires PatchLoader)", "Pełny tryb (limity 262 144, wymaga PatchLoader)", "Vollmodus (Limits 262 144, benötigt PatchLoader)", "Mode complet (limites 262 144, PatchLoader requis)", "Modo completo (límites 262 144, requiere PatchLoader)", "Полный режим (лимиты 262 144, нужен PatchLoader)", "Modo completo (limites 262 144, requer PatchLoader)", "完整模式（上限 262 144，需要 PatchLoader）" },
            ["opcje_pelny"] = new[] { "Convert the game and replace mod DLL files (after restarting the game)", "Przerabiaj grę i podmieniaj pliki DLL modów (od następnego uruchomienia gry)", "Spiel umwandeln und Mod-DLLs ersetzen (nach Neustart)", "Convertir le jeu et remplacer les DLL des mods (après redémarrage)", "Convertir el juego y sustituir las DLL de los mods (tras reiniciar)", "Переделывать игру и заменять DLL модов (после перезапуска)", "Converter o jogo e substituir as DLLs dos mods (após reiniciar)", "转换游戏并替换模组 DLL（重启游戏后生效）" },
            ["opcje_stan"] = new[] { "Status: {0}", "Stan: {0}", "Status: {0}", "État : {0}", "Estado: {0}", "Состояние: {0}", "Estado: {0}", "状态：{0}" },
            ["stan_aktywny"] = new[] { "full mode active", "pełny tryb aktywny", "Vollmodus aktiv", "mode complet actif", "modo completo activo", "полный режим активен", "modo completo ativo", "完整模式已启用" },
            ["stan_po_restarcie"] = new[] { "full mode enabled – restart the game", "pełny tryb włączony – uruchom grę ponownie", "Vollmodus aktiviert – Spiel neu starten", "mode complet activé – redémarrez le jeu", "modo completo activado – reinicia el juego", "полный режим включён – перезапустите игру", "modo completo ativado – reinicie o jogo", "完整模式已启用 —— 请重启游戏" },
            ["stan_wylaczony"] = new[] { "basic mode (limits up to 65 536)", "tryb podstawowy (limity do 65 536)", "Basismodus (Limits bis 65 536)", "mode de base (limites jusqu'à 65 536)", "modo básico (límites hasta 65 536)", "базовый режим (лимиты до 65 536)", "modo básico (limites até 65 536)", "基础模式（上限最高 65 536）" },
            ["opcje_jezyk"] = new[] { "Language", "Język", "Sprache", "Langue", "Idioma", "Язык", "Idioma", "语言" },
            ["opcje_jezyk_auto"] = new[] { "Automatic (game language)", "Automatycznie (język gry)", "Automatisch (Spielsprache)", "Automatique (langue du jeu)", "Automático (idioma del juego)", "Автоматически (язык игры)", "Automático (idioma do jogo)", "自动（游戏语言）", "자동 (게임 언어)" },
            ["opcje_okno"] = new[] { "Limits window: Alt+L (in game)", "Okno limitów: Alt+L (w grze)", "Limitfenster: Alt+L (im Spiel)", "Fenêtre des limites : Alt+L (en jeu)", "Ventana de límites: Alt+L (en partida)", "Окно лимитов: Alt+L (в игре)", "Janela de limites: Alt+L (no jogo)", "上限窗口：Alt+L（游戏中）" },
            ["nazwa_odcinki_wezly"] = new[] { "Segments and nodes", "Odcinki i węzły", "Segmente und Knoten", "Segments et nœuds", "Segmentos y nodos", "Сегменты и узлы", "Segmentos e nós", "路段和节点" },
        };
    }
}
