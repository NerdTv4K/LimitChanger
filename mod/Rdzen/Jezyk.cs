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

        // Kolejność: en, pl, de, fr, es, ru, pt, zh, ko.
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
                "提高游戏上限（建筑、道路、车辆、道具、市民、树木……）。上限窗口：Alt+L。", "게임 한도를 높입니다 (건물, 도로, 차량, 소품, 시민, 나무…). 한도 창: Alt+L." },
            ["okno_tytul"] = new[] { "City limits", "Limity miasta", "Stadtlimits", "Limites de la ville", "Límites de la ciudad", "Лимиты города", "Limites da cidade", "城市上限", "도시 한도" },
            ["sekcja_mieszkancy"] = new[] { "Citizens", "Mieszkańcy", "Bürger", "Citoyens", "Ciudadanos", "Жители", "Cidadãos", "市民", "시민" },
            ["sekcja_ruch"] = new[] { "Traffic", "Ruch", "Verkehr", "Trafic", "Tráfico", "Транспорт", "Tráfego", "交通", "교통" },
            ["sekcja_zabudowa"] = new[] { "Buildings & networks", "Zabudowa i sieci", "Gebäude & Netze", "Bâtiments et réseaux", "Edificios y redes", "Здания и сети", "Edifícios e redes", "建筑与路网", "건물 및 네트워크" },
            ["sekcja_przyroda"] = new[] { "Nature & decoration", "Przyroda i dekoracje", "Natur & Dekoration", "Nature et décoration", "Naturaleza y decoración", "Природа и декор", "Natureza e decoração", "自然与装饰", "자연 및 장식" },
            ["mieszkancy"] = new[] { "Citizens", "Mieszkańcy", "Bürger", "Citoyens", "Ciudadanos", "Жители", "Cidadãos", "市民", "시민" },
            ["jednostki"] = new[] { "Citizen units", "Jednostki mieszkańców", "Bürgereinheiten", "Unités de citoyens", "Unidades de ciudadanos", "Ячейки жителей", "Unidades de cidadãos", "市民单元", "시민 단위" },
            ["postacie"] = new[] { "Moving citizens (incl. animals)", "Postacie w ruchu (ze zwierzętami)", "Bürger unterwegs (inkl. Tiere)", "Citoyens en déplacement (avec animaux)", "Ciudadanos en movimiento (con animales)", "Жители в пути (с животными)", "Cidadãos em movimento (com animais)", "移动中的市民（含动物）", "이동 중인 시민 (동물 포함)" },
            ["pojazdy"] = new[] { "Vehicles", "Pojazdy", "Fahrzeuge", "Véhicules", "Vehículos", "Транспорт", "Veículos", "车辆", "차량" },
            ["zaparkowane"] = new[] { "Parked vehicles", "Pojazdy zaparkowane", "Geparkte Fahrzeuge", "Véhicules garés", "Vehículos aparcados", "Припаркованный транспорт", "Veículos estacionados", "停放车辆", "주차된 차량" },
            ["sciezki"] = new[] { "Path units (pathfinding)", "Ścieżki (wyznaczanie tras)", "Pfadeinheiten (Routensuche)", "Unités de chemin (itinéraires)", "Unidades de ruta (búsqueda de rutas)", "Пути (поиск маршрутов)", "Unidades de caminho (rotas)", "寻路单元", "경로 단위 (경로 탐색)" },
            ["linie"] = new[] { "Public transport lines", "Linie transportu publicznego", "Linien des ÖPNV", "Lignes de transport public", "Líneas de transporte público", "Линии общественного транспорта", "Linhas de transporte público", "公共交通线路", "대중교통 노선" },
            ["budynki"] = new[] { "Buildings", "Budynki", "Gebäude", "Bâtiments", "Edificios", "Здания", "Edifícios", "建筑", "건물" },
            ["odcinki"] = new[] { "Road & rail segments", "Odcinki dróg i torów", "Straßen- & Gleissegmente", "Segments de routes et voies", "Segmentos de vías", "Сегменты дорог и путей", "Segmentos de vias", "道路与轨道路段", "도로 및 철도 구간" },
            ["wezly"] = new[] { "Road & rail nodes", "Węzły dróg i torów", "Straßen- & Gleisknoten", "Nœuds de routes et voies", "Nodos de vías", "Узлы дорог и путей", "Nós de vias", "道路与轨道节点", "도로 및 철도 노드" },
            ["pasy"] = new[] { "Lanes", "Pasy ruchu", "Fahrspuren", "Voies", "Carriles", "Полосы", "Faixas", "车道", "차선" },
            ["bloki"] = new[] { "Zone blocks", "Bloki stref", "Zonenblöcke", "Blocs de zones", "Bloques de zonas", "Блоки зон", "Blocos de zonas", "分区块", "구역 블록" },
            ["drzewa"] = new[] { "Trees", "Drzewa", "Bäume", "Arbres", "Árboles", "Деревья", "Árvores", "树木", "나무" },
            ["propy"] = new[] { "Props", "Obiekty dekoracyjne", "Requisiten", "Accessoires", "Objetos decorativos", "Объекты декора", "Objetos decorativos", "道具", "소품" },
            // {0} = limit gry, {1} = krotność
            ["limit_gry"] = new[] { "game: {0}  ·  now ×{1}", "w grze: {0}  ·  teraz ×{1}", "Spiel: {0}  ·  jetzt ×{1}", "jeu : {0}  ·  maintenant ×{1}", "juego: {0}  ·  ahora ×{1}", "в игре: {0}  ·  сейчас ×{1}", "jogo: {0}  ·  agora ×{1}", "原版：{0}  ·  现在 ×{1}", "게임: {0}  ·  현재 ×{1}" },
            ["limit_gry_bez"] = new[] { "game: {0}  ·  unchanged", "w grze: {0}  ·  bez zmian", "Spiel: {0}  ·  unverändert", "jeu : {0}  ·  inchangé", "juego: {0}  ·  sin cambios", "в игре: {0}  ·  без изменений", "jogo: {0}  ·  inalterado", "原版：{0}  ·  未改变", "게임: {0}  ·  변경 없음" },
            // {0} = nazwa limitu, {1} = mod
            ["uwaga_mod"] = new[] {
                "{0}: unchanged – the enabled mod {1} uses arrays of the game's size.",
                "{0}: bez zmian – włączony mod {1} ma tablice o rozmiarze z gry.",
                "{0}: unverändert – die aktive Mod {1} nutzt Arrays in Spielgröße.",
                "{0} : inchangé – le mod actif {1} utilise des tableaux de taille d'origine.",
                "{0}: sin cambios – el mod activo {1} usa tablas del tamaño del juego.",
                "{0}: без изменений – включённый мод {1} использует массивы исходного размера.",
                "{0}: inalterado – o mod ativo {1} usa tabelas do tamanho do jogo.",
                "{0}：未改变 —— 已启用的模组 {1} 使用原版大小的数组。", "{0}: 변경 없음 – 활성화된 모드 {1}이(가) 게임 크기의 배열을 사용합니다." },
            ["uwaga_drzewa"] = new[] {
                "Trees: unchanged – the tree limit is handled by the enabled mod {0}.",
                "Drzewa: bez zmian – limit drzew obsługuje włączony mod {0}.",
                "Bäume: unverändert – das Baumlimit übernimmt die aktive Mod {0}.",
                "Arbres : inchangé – la limite d'arbres est gérée par le mod actif {0}.",
                "Árboles: sin cambios – el límite de árboles lo gestiona el mod activo {0}.",
                "Деревья: без изменений – лимитом деревьев управляет включённый мод {0}.",
                "Árvores: inalterado – o limite de árvores é controlado pelo mod ativo {0}.",
                "树木：未改变 —— 树木上限由已启用的模组 {0} 管理。", "나무: 변경 없음 – 나무 한도는 활성화된 모드 {0}이(가) 처리합니다." },
            // Okno powitalne i ta sama informacja w opcjach moda (kolejność: en, pl, de, fr, es, ru, pt, zh, ko).
            ["powitanie_tytul"] = new[] { "Limit Changer – important info", "Limit Changer – ważna informacja", "Limit Changer – wichtige Info",
                "Limit Changer – information importante", "Limit Changer – información importante", "Limit Changer – важная информация",
                "Limit Changer – informação importante", "Limit Changer – 重要信息", "Limit Changer – 중요 안내" },
            ["aktualizacja_tytul"] = new[] { "Limit Changer updated to {0}", "Limit Changer zaktualizowany do {0}", "Limit Changer auf {0} aktualisiert",
                "Limit Changer mis à jour en {0}", "Limit Changer actualizado a {0}", "Limit Changer обновлён до {0}",
                "Limit Changer atualizado para {0}", "Limit Changer 已更新到 {0}", "Limit Changer {0}(으)로 업데이트됨" },
            // Wspólne okno, gdy kilka modów NerdTV ma coś do pokazania naraz.
            ["nerdtv_witaj_wiele"] = new[] { "Welcome to NerdTV mods!", "Witaj w modach NerdTV!", "Willkommen bei den NerdTV-Mods!",
                "Bienvenue dans les mods NerdTV !", "¡Bienvenido a los mods de NerdTV!", "Добро пожаловать в моды NerdTV!",
                "Bem-vindo aos mods da NerdTV!", "欢迎使用 NerdTV 模组！", "NerdTV 모드에 오신 것을 환영합니다!" },
            ["nerdtv_aktualizacje_wiele"] = new[] { "NerdTV mods – what's new", "Mody NerdTV – co nowego", "NerdTV-Mods – Neuigkeiten",
                "Mods NerdTV – nouveautés", "Mods de NerdTV – novedades", "Моды NerdTV – что нового", "Mods da NerdTV – novidades",
                "NerdTV 模组 – 更新内容", "NerdTV 모드 – 새 소식" },
            ["nerdtv_nowy"] = new[] { "new", "nowy", "neu", "nouveau", "nuevo", "новый", "novo", "新", "새로 추가" },
            ["aktualizacja_co"] = new[] { "What's new:", "Co poprawiono:", "Was ist neu:", "Nouveautés :", "Novedades:", "Что нового:", "Novidades:", "更新内容：", "변경 사항:" },
            // Lista zmian bieżącej wersji (przy każdym wydaniu podmień treść).
            ["zmiany"] = new[] {
                "• Full mode: new transport lines (e.g. with Improved Public Transport 2) never sent out vehicles. Cause: the game simulates one line per frame by line number = frame & 255, so lines 256–511 never got a simulation step; new lines also got the highest free number (511). Fix: lines 256–511 are simulated in the same rhythm as the rest, and new lines get the lowest free number again.\n• Cities saved with More Network Capacity (More Nodes/Segments) can now be opened with Limit Changer instead of it. Cause: that mod saves road nodes and segments, power and water data in 65 024-entry arrays, so the save could not be read without it. Fix: Limit Changer recognises its marker and reads these arrays (including Adaptive Networks data) in their saved size.",
                "• Tryb pełny: nowe linie transportu (np. z Improved Public Transport 2) nie wypuszczały pojazdów. Przyczyna: gra symuluje jedną linię na klatkę o numerze = klatka & 255, więc linie 256–511 nigdy nie dostawały kroku symulacji; do tego nowe linie dostawały najwyższy wolny numer (511). Poprawka: linie 256–511 są symulowane w tym samym rytmie co reszta, a nowe linie znów dostają najniższy wolny numer.\n• Miasta zapisane z More Network Capacity (More Nodes/Segments) otworzysz teraz z Limit Changerem zamiast niego. Przyczyna: ten mod zapisuje węzły i odcinki dróg oraz dane prądu i wody w tablicach po 65 024 wpisy, więc zapisu nie dało się odczytać bez niego. Poprawka: Limit Changer rozpoznaje jego znacznik i czyta te tablice (także dane Adaptive Networks) w zapisanym rozmiarze.",
                "• Vollmodus: Neue Verkehrslinien (z. B. mit Improved Public Transport 2) schickten nie Fahrzeuge los. Ursache: Das Spiel simuliert pro Frame eine Linie mit der Nummer Frame & 255, Linien 256–511 bekamen also nie einen Simulationsschritt; neue Linien erhielten zudem die höchste freie Nummer (511). Lösung: Linien 256–511 werden im gleichen Takt simuliert wie die übrigen, neue Linien bekommen wieder die niedrigste freie Nummer.\n• Mit More Network Capacity (More Nodes/Segments) gespeicherte Städte lassen sich jetzt mit Limit Changer statt mit diesem Mod öffnen. Ursache: Der Mod speichert Straßenknoten und -segmente sowie Strom- und Wasserdaten in Arrays mit 65 024 Einträgen, daher war der Spielstand ohne ihn nicht lesbar. Lösung: Limit Changer erkennt seine Markierung und liest diese Arrays (auch Adaptive-Networks-Daten) in der gespeicherten Größe.",
                "• Mode complet : les nouvelles lignes de transport (p. ex. avec Improved Public Transport 2) n'envoyaient jamais de véhicules. Cause : le jeu simule une ligne par image, numéro = image & 255, donc les lignes 256–511 n'étaient jamais simulées ; de plus, les nouvelles lignes recevaient le numéro libre le plus élevé (511). Correction : les lignes 256–511 sont simulées au même rythme que les autres et les nouvelles lignes reçoivent à nouveau le plus petit numéro libre.\n• Les villes sauvegardées avec More Network Capacity (More Nodes/Segments) s'ouvrent maintenant avec Limit Changer à sa place. Cause : ce mod enregistre les nœuds et segments de route ainsi que l'électricité et l'eau dans des tableaux de 65 024 entrées, la sauvegarde était donc illisible sans lui. Correction : Limit Changer reconnaît son marqueur et lit ces tableaux (y compris les données Adaptive Networks) à leur taille enregistrée.",
                "• Modo completo: las nuevas líneas de transporte (p. ej. con Improved Public Transport 2) nunca enviaban vehículos. Causa: el juego simula una línea por fotograma con número = fotograma & 255, así que las líneas 256–511 nunca se simulaban; además, las líneas nuevas recibían el número libre más alto (511). Solución: las líneas 256–511 se simulan al mismo ritmo que las demás y las nuevas vuelven a recibir el número libre más bajo.\n• Las ciudades guardadas con More Network Capacity (More Nodes/Segments) ahora se abren con Limit Changer en su lugar. Causa: ese mod guarda nodos y segmentos de carretera y los datos de electricidad y agua en tablas de 65 024 entradas, así que la partida no se podía leer sin él. Solución: Limit Changer reconoce su marca y lee esas tablas (también los datos de Adaptive Networks) en el tamaño guardado.",
                "• Полный режим: новые линии транспорта (например, с Improved Public Transport 2) не выпускали транспорт. Причина: игра симулирует одну линию за кадр с номером = кадр & 255, поэтому линии 256–511 никогда не симулировались; к тому же новые линии получали самый большой свободный номер (511). Исправление: линии 256–511 симулируются в том же ритме, что и остальные, а новые линии снова получают наименьший свободный номер.\n• Города, сохранённые с More Network Capacity (More Nodes/Segments), теперь открываются с Limit Changer вместо него. Причина: этот мод сохраняет узлы и сегменты дорог, данные электричества и воды в массивах по 65 024 записи, поэтому без него сохранение не читалось. Исправление: Limit Changer распознаёт его метку и читает эти массивы (включая данные Adaptive Networks) в сохранённом размере.",
                "• Modo completo: novas linhas de transporte (ex.: com Improved Public Transport 2) nunca enviavam veículos. Causa: o jogo simula uma linha por quadro com número = quadro & 255, então as linhas 256–511 nunca eram simuladas; além disso, novas linhas recebiam o maior número livre (511). Correção: as linhas 256–511 são simuladas no mesmo ritmo das outras e novas linhas voltam a receber o menor número livre.\n• Cidades salvas com More Network Capacity (More Nodes/Segments) agora abrem com o Limit Changer no lugar dele. Causa: esse mod salva nós e segmentos de vias e os dados de energia e água em tabelas de 65 024 entradas, então o jogo salvo não podia ser lido sem ele. Correção: o Limit Changer reconhece a marca dele e lê essas tabelas (inclusive os dados do Adaptive Networks) no tamanho salvo.",
                "• 完整模式：新建的交通线路（例如配合 Improved Public Transport 2）从不发车。原因：游戏每帧只模拟一条线路，编号 = 帧 & 255，因此 256–511 号线路从未被模拟；此外新线路会拿到最大的空闲编号（511）。修复：256–511 号线路按与其他线路相同的节奏模拟，新线路重新使用最小的空闲编号。\n• 使用 More Network Capacity（More Nodes/Segments）保存的城市现在可以用 Limit Changer 代替它打开。原因：该模组把道路节点、路段以及电力和供水数据保存在 65 024 项的数组中，没有它就无法读取存档。修复：Limit Changer 识别它的标记，并按保存时的大小读取这些数组（包括 Adaptive Networks 数据）。",
                "• 전체 모드: 새 대중교통 노선(예: Improved Public Transport 2 사용 시)이 차량을 출발시키지 않았습니다. 원인: 게임은 프레임마다 번호 = 프레임 & 255인 노선 하나만 시뮬레이션하므로 256–511번 노선은 한 번도 시뮬레이션되지 않았고, 새 노선은 가장 큰 빈 번호(511)를 받았습니다. 수정: 256–511번 노선을 다른 노선과 같은 주기로 시뮬레이션하고, 새 노선은 다시 가장 작은 빈 번호를 받습니다.\n• More Network Capacity(More Nodes/Segments)로 저장한 도시를 이제 그 모드 대신 Limit Changer로 열 수 있습니다. 원인: 이 모드는 도로 노드·세그먼트와 전기·수도 데이터를 65 024개 항목 배열로 저장하므로, 그 모드 없이는 저장 파일을 읽을 수 없었습니다. 수정: Limit Changer가 그 표식을 인식하고 이 배열들(Adaptive Networks 데이터 포함)을 저장된 크기 그대로 읽습니다." },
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
                "注意：{0} 接管了树木上限，但没有提高它 —— 仍为 {1}。请禁用 {0} 并重新启动游戏，Limit Changer 会将树木上限提高到 2 097 152。", "경고: {0}이(가) 나무 한도를 처리하지만 높이지 않았습니다 – 여전히 {1}입니다. {0}을(를) 끄고 게임을 다시 시작하면 Limit Changer가 나무 한도를 2 097 152로 높입니다." },
            ["uwaga_pelny"] = new[] {
                "Full mode is off – buildings, roads, nodes, zone blocks, vehicles, props and moving citizens stop at 65 536. Enable full mode in the mod options (requires PatchLoader).",
                "Pełny tryb wyłączony – budynki, drogi, węzły, bloki stref, pojazdy, obiekty dekoracyjne i postacie w ruchu kończą się na 65 536. Pełny tryb włączysz w opcjach moda (wymaga PatchLoader).",
                "Vollmodus aus – Gebäude, Straßen, Knoten, Zonenblöcke, Fahrzeuge, Requisiten und Bürger unterwegs enden bei 65 536. Vollmodus in den Mod-Optionen aktivieren (benötigt PatchLoader).",
                "Mode complet désactivé – bâtiments, routes, nœuds, blocs de zones, véhicules, accessoires et citoyens en déplacement s'arrêtent à 65 536. Activez le mode complet dans les options du mod (PatchLoader requis).",
                "Modo completo desactivado – edificios, vías, nodos, bloques de zonas, vehículos, objetos decorativos y ciudadanos en movimiento llegan a 65 536. Activa el modo completo en las opciones del mod (requiere PatchLoader).",
                "Полный режим выключен – здания, дороги, узлы, блоки зон, транспорт, объекты декора и жители в пути ограничены 65 536. Включите полный режим в настройках мода (нужен PatchLoader).",
                "Modo completo desligado – edifícios, vias, nós, blocos de zonas, veículos, objetos decorativos e cidadãos em movimento param em 65 536. Ative o modo completo nas opções do mod (requer PatchLoader).",
                "完整模式已关闭 —— 建筑、道路、节点、分区块、车辆、道具和移动中的市民上限为 65 536。请在模组选项中启用完整模式（需要 PatchLoader）。", "전체 모드가 꺼져 있습니다 – 건물, 도로, 노드, 구역 블록, 차량, 소품, 이동 중인 시민은 65 536에서 멈춥니다. 모드 옵션에서 전체 모드를 켜세요 (PatchLoader 필요)." },
            ["restart_wlaczony"] = new[] {
                "Full mode is enabled.\n\nRESTART THE GAME now (quit to desktop and start it again) – the higher limits start working only after a restart. Cities saved in full mode open only after that restart.",
                "Pełny tryb jest włączony.\n\nURUCHOM GRĘ PONOWNIE (wyjdź do pulpitu i uruchom ją jeszcze raz) – wyższe limity zaczną działać dopiero po restarcie. Miasta zapisane w pełnym trybie otworzysz dopiero po tym restarcie.",
                "Der Vollmodus ist aktiviert.\n\nSTARTE DAS SPIEL NEU (zum Desktop beenden und erneut starten) – die höheren Limits wirken erst nach einem Neustart. Im Vollmodus gespeicherte Städte lassen sich erst danach öffnen.",
                "Le mode complet est activé.\n\nREDÉMARREZ LE JEU (quittez vers le bureau puis relancez-le) – les limites plus élevées ne fonctionnent qu'après un redémarrage. Les villes sauvegardées en mode complet ne s'ouvrent qu'après ce redémarrage.",
                "El modo completo está activado.\n\nREINICIA EL JUEGO (sal al escritorio y vuelve a iniciarlo): los límites más altos solo funcionan tras reiniciar. Las ciudades guardadas en modo completo solo se abren después de ese reinicio.",
                "Полный режим включён.\n\nПЕРЕЗАПУСТИТЕ ИГРУ (выйдите на рабочий стол и запустите снова) – повышенные лимиты заработают только после перезапуска. Города, сохранённые в полном режиме, откроются только после него.",
                "O modo completo está ativado.\n\nREINICIE O JOGO (saia para a área de trabalho e inicie de novo) – os limites maiores só funcionam após reiniciar. Cidades salvas no modo completo só abrem depois desse reinício.",
                "完整模式已启用。\n\n请立即重启游戏（退出到桌面后重新启动）—— 更高的上限只有在重启后才会生效。以完整模式保存的城市也只能在重启后打开。", "전체 모드가 켜졌습니다.\n\n지금 게임을 다시 시작하세요 (바탕화면으로 나간 뒤 다시 실행) – 높은 한도는 재시작 후에야 작동합니다. 전체 모드로 저장한 도시는 재시작 후에만 열립니다." },
            ["restart_wylaczony"] = new[] {
                "Full mode is disabled. The original files of your other mods have been restored.\n\nRESTART THE GAME now (quit to desktop and start it again) for the change to take effect.",
                "Pełny tryb jest wyłączony. Oryginalne pliki Twoich innych modów zostały przywrócone.\n\nURUCHOM GRĘ PONOWNIE (wyjdź do pulpitu i uruchom ją jeszcze raz), żeby zmiana zadziałała.",
                "Der Vollmodus ist deaktiviert. Die Originaldateien deiner anderen Mods wurden wiederhergestellt.\n\nSTARTE DAS SPIEL NEU (zum Desktop beenden und erneut starten), damit die Änderung wirkt.",
                "Le mode complet est désactivé. Les fichiers d'origine de vos autres mods ont été restaurés.\n\nREDÉMARREZ LE JEU (quittez vers le bureau puis relancez-le) pour appliquer le changement.",
                "El modo completo está desactivado. Se restauraron los archivos originales de tus otros mods.\n\nREINICIA EL JUEGO (sal al escritorio y vuelve a iniciarlo) para aplicar el cambio.",
                "Полный режим выключен. Исходные файлы ваших других модов восстановлены.\n\nПЕРЕЗАПУСТИТЕ ИГРУ (выйдите на рабочий стол и запустите снова), чтобы изменение вступило в силу.",
                "O modo completo está desativado. Os arquivos originais dos seus outros mods foram restaurados.\n\nREINICIE O JOGO (saia para a área de trabalho e inicie de novo) para aplicar a mudança.",
                "完整模式已关闭。你其他模组的原始文件已恢复。\n\n请立即重启游戏（退出到桌面后重新启动）以使更改生效。", "전체 모드가 꺼졌습니다. 다른 모드의 원본 파일이 복원되었습니다.\n\n변경을 적용하려면 지금 게임을 다시 시작하세요 (바탕화면으로 나간 뒤 다시 실행)." },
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
                "道具：未改变 —— 道具上限由已启用的模组 {0} 管理。", "소품: 변경 없음 – 소품 한도는 활성화된 모드 {0}이(가) 처리합니다." },
            ["blad_zapis_pelny"] = new[] {
                "Limit Changer: this city was saved in full mode (limits 262 144). It can only be opened with full mode active (PatchLoader + full mode enabled in the mod options, then restart the game). Loading stopped – the save file was not changed.",
                "Limit Changer: to miasto zapisano w pełnym trybie (limity 262 144). Otworzysz je tylko przy aktywnym pełnym trybie (PatchLoader + pełny tryb w opcjach moda, potem restart gry). Wczytywanie przerwane – plik zapisu nie został zmieniony.",
                "Limit Changer: Diese Stadt wurde im Vollmodus gespeichert (Limits 262 144). Sie lässt sich nur mit aktivem Vollmodus öffnen (PatchLoader + Vollmodus in den Mod-Optionen, dann Spiel neu starten). Laden abgebrochen – der Spielstand wurde nicht verändert.",
                "Limit Changer : cette ville a été sauvegardée en mode complet (limites 262 144). Elle ne s'ouvre qu'avec le mode complet actif (PatchLoader + mode complet dans les options du mod, puis redémarrer le jeu). Chargement arrêté – la sauvegarde n'a pas été modifiée.",
                "Limit Changer: esta ciudad se guardó en modo completo (límites 262 144). Solo se abre con el modo completo activo (PatchLoader + modo completo en las opciones del mod, luego reinicia el juego). Carga detenida – la partida guardada no se modificó.",
                "Limit Changer: этот город сохранён в полном режиме (лимиты 262 144). Его можно открыть только при активном полном режиме (PatchLoader + полный режим в настройках мода, затем перезапуск игры). Загрузка остановлена – файл сохранения не изменён.",
                "Limit Changer: esta cidade foi salva no modo completo (limites 262 144). Só abre com o modo completo ativo (PatchLoader + modo completo nas opções do mod, depois reinicie o jogo). Carregamento interrompido – o arquivo salvo não foi alterado.",
                "Limit Changer：此城市以完整模式保存（上限 262 144），只能在完整模式启用时打开（PatchLoader + 在模组选项中启用完整模式，然后重启游戏）。已停止加载 —— 存档文件未被修改。", "Limit Changer: 이 도시는 전체 모드(한도 262 144)로 저장되었습니다. 전체 모드가 활성화된 상태에서만 열 수 있습니다 (PatchLoader + 모드 옵션에서 전체 모드 켜기, 그다음 게임 재시작). 불러오기를 중단했습니다 – 저장 파일은 변경되지 않았습니다." },
            ["zgoda_tytul"] = new[] { "Limit Changer – full mode", "Limit Changer – pełny tryb", "Limit Changer – Vollmodus", "Limit Changer – mode complet", "Limit Changer – modo completo", "Limit Changer – полный режим", "Limit Changer – modo completo", "Limit Changer —— 完整模式", "Limit Changer – 전체 모드" },
            ["zgoda_opis"] = new[] {
                "Full mode raises the limits of buildings, roads, nodes, zone blocks, vehicles and props to 262 144 (4× more than without it).\n\nIt requires the PatchLoader mod. On every game start it changes the game code in memory and REPLACES the DLL files of other mods with converted versions (originals are kept next to them as *.dll.lbg_oryginal and are restored when full mode is turned off in the mod options). Cities saved in full mode can only be opened in full mode.\n\nEnable full mode? It takes effect after restarting the game.",
                "Pełny tryb podnosi limity budynków, dróg, węzłów, bloków stref, pojazdów i obiektów dekoracyjnych do 262 144 (4× więcej niż bez niego).\n\nWymaga moda PatchLoader. Przy każdym starcie gry zmienia w pamięci kod gry oraz PODMIENIA pliki DLL innych modów na przerobione wersje (oryginały zostają obok jako *.dll.lbg_oryginal i wracają po wyłączeniu pełnego trybu w opcjach moda). Miasta zapisane w pełnym trybie otworzysz tylko w pełnym trybie.\n\nWłączyć pełny tryb? Zadziała po ponownym uruchomieniu gry.",
                "Der Vollmodus erhöht die Limits für Gebäude, Straßen, Knoten, Zonenblöcke, Fahrzeuge und Requisiten auf 262 144 (4× mehr als ohne).\n\nBenötigt die Mod PatchLoader. Bei jedem Spielstart ändert er den Spielcode im Speicher und ERSETZT die DLL-Dateien anderer Mods durch umgewandelte Versionen (Originale bleiben daneben als *.dll.lbg_oryginal und werden beim Ausschalten des Vollmodus in den Mod-Optionen wiederhergestellt). Im Vollmodus gespeicherte Städte lassen sich nur im Vollmodus öffnen.\n\nVollmodus aktivieren? Wirkt nach einem Neustart des Spiels.",
                "Le mode complet porte les limites des bâtiments, routes, nœuds, blocs de zones, véhicules et accessoires à 262 144 (4× plus que sans).\n\nIl nécessite le mod PatchLoader. À chaque lancement, il modifie le code du jeu en mémoire et REMPLACE les fichiers DLL des autres mods par des versions converties (les originaux restent à côté en *.dll.lbg_oryginal et sont restaurés quand vous désactivez le mode complet dans les options du mod). Les villes sauvegardées en mode complet ne s'ouvrent qu'en mode complet.\n\nActiver le mode complet ? Effectif après redémarrage du jeu.",
                "El modo completo sube los límites de edificios, vías, nodos, bloques de zonas, vehículos y objetos decorativos a 262 144 (4× más que sin él).\n\nRequiere el mod PatchLoader. En cada inicio del juego cambia el código del juego en memoria y SUSTITUYE los archivos DLL de otros mods por versiones convertidas (los originales quedan al lado como *.dll.lbg_oryginal y se restauran al desactivar el modo completo en las opciones del mod). Las ciudades guardadas en modo completo solo se abren en modo completo.\n\n¿Activar el modo completo? Funcionará tras reiniciar el juego.",
                "Полный режим поднимает лимиты зданий, дорог, узлов, блоков зон, транспорта и объектов декора до 262 144 (в 4 раза больше).\n\nНужен мод PatchLoader. При каждом запуске игры он меняет код игры в памяти и ЗАМЕНЯЕТ DLL-файлы других модов на переделанные версии (оригиналы остаются рядом как *.dll.lbg_oryginal и возвращаются при выключении полного режима в настройках мода). Города, сохранённые в полном режиме, открываются только в полном режиме.\n\nВключить полный режим? Сработает после перезапуска игры.",
                "O modo completo aumenta os limites de edifícios, vias, nós, blocos de zonas, veículos e objetos decorativos para 262 144 (4× mais do que sem ele).\n\nRequer o mod PatchLoader. A cada início do jogo altera o código do jogo na memória e SUBSTITUI os arquivos DLL de outros mods por versões convertidas (os originais ficam ao lado como *.dll.lbg_oryginal e são restaurados ao desligar o modo completo nas opções do mod). Cidades salvas no modo completo só abrem no modo completo.\n\nAtivar o modo completo? Funciona após reiniciar o jogo.",
                "完整模式将建筑、道路、节点、分区块、车辆和道具的上限提高到 262 144（是原来的 4 倍）。\n\n需要 PatchLoader 模组。每次启动游戏时，它会在内存中修改游戏代码，并将其他模组的 DLL 文件替换为转换后的版本（原文件以 *.dll.lbg_oryginal 保留在旁边，在模组选项中关闭完整模式后会恢复）。在完整模式下保存的城市只能在完整模式下打开。\n\n启用完整模式？重启游戏后生效。", "전체 모드는 건물, 도로, 노드, 구역 블록, 차량, 소품의 한도를 262 144로 높입니다 (없을 때보다 4배).\n\nPatchLoader 모드가 필요합니다. 게임을 시작할 때마다 메모리에서 게임 코드를 바꾸고 다른 모드의 DLL 파일을 변환된 버전으로 교체합니다 (원본은 옆에 *.dll.lbg_oryginal로 보관되며, 모드 옵션에서 전체 모드를 끄면 복원됩니다). 전체 모드로 저장한 도시는 전체 모드에서만 열 수 있습니다.\n\n전체 모드를 켤까요? 게임을 다시 시작한 후 적용됩니다." },
            ["opcje_grupa"] = new[] { "Full mode (limits 262 144, requires PatchLoader)", "Pełny tryb (limity 262 144, wymaga PatchLoader)", "Vollmodus (Limits 262 144, benötigt PatchLoader)", "Mode complet (limites 262 144, PatchLoader requis)", "Modo completo (límites 262 144, requiere PatchLoader)", "Полный режим (лимиты 262 144, нужен PatchLoader)", "Modo completo (limites 262 144, requer PatchLoader)", "完整模式（上限 262 144，需要 PatchLoader）", "전체 모드 (한도 262 144, PatchLoader 필요)" },
            ["opcje_pelny"] = new[] { "Convert the game and replace mod DLL files (after restarting the game)", "Przerabiaj grę i podmieniaj pliki DLL modów (od następnego uruchomienia gry)", "Spiel umwandeln und Mod-DLLs ersetzen (nach Neustart)", "Convertir le jeu et remplacer les DLL des mods (après redémarrage)", "Convertir el juego y sustituir las DLL de los mods (tras reiniciar)", "Переделывать игру и заменять DLL модов (после перезапуска)", "Converter o jogo e substituir as DLLs dos mods (após reiniciar)", "转换游戏并替换模组 DLL（重启游戏后生效）", "게임을 변환하고 모드 DLL 파일 교체 (게임 재시작 후)" },
            ["opcje_stan"] = new[] { "Status: {0}", "Stan: {0}", "Status: {0}", "État : {0}", "Estado: {0}", "Состояние: {0}", "Estado: {0}", "状态：{0}", "상태: {0}" },
            ["stan_aktywny"] = new[] { "full mode active", "pełny tryb aktywny", "Vollmodus aktiv", "mode complet actif", "modo completo activo", "полный режим активен", "modo completo ativo", "完整模式已启用", "전체 모드 활성" },
            ["stan_po_restarcie"] = new[] { "full mode enabled – restart the game", "pełny tryb włączony – uruchom grę ponownie", "Vollmodus aktiviert – Spiel neu starten", "mode complet activé – redémarrez le jeu", "modo completo activado – reinicia el juego", "полный режим включён – перезапустите игру", "modo completo ativado – reinicie o jogo", "完整模式已启用 —— 请重启游戏", "전체 모드 켜짐 – 게임을 다시 시작하세요" },
            ["stan_wylaczony"] = new[] { "basic mode (limits up to 65 536)", "tryb podstawowy (limity do 65 536)", "Basismodus (Limits bis 65 536)", "mode de base (limites jusqu'à 65 536)", "modo básico (límites hasta 65 536)", "базовый режим (лимиты до 65 536)", "modo básico (limites até 65 536)", "基础模式（上限最高 65 536）", "기본 모드 (한도 최대 65 536)" },
            ["opcje_jezyk"] = new[] { "Language", "Język", "Sprache", "Langue", "Idioma", "Язык", "Idioma", "语言", "언어" },
            ["opcje_jezyk_auto"] = new[] { "Automatic (game language)", "Automatycznie (język gry)", "Automatisch (Spielsprache)", "Automatique (langue du jeu)", "Automático (idioma del juego)", "Автоматически (язык игры)", "Automático (idioma do jogo)", "自动（游戏语言）", "자동 (게임 언어)" },
            ["opcje_okno"] = new[] { "Limits window: Alt+L (in game)", "Okno limitów: Alt+L (w grze)", "Limitfenster: Alt+L (im Spiel)", "Fenêtre des limites : Alt+L (en jeu)", "Ventana de límites: Alt+L (en partida)", "Окно лимитов: Alt+L (в игре)", "Janela de limites: Alt+L (no jogo)", "上限窗口：Alt+L（游戏中）", "한도 창: Alt+L (게임 중)" },
            ["nazwa_odcinki_wezly"] = new[] { "Segments and nodes", "Odcinki i węzły", "Segmente und Knoten", "Segments et nœuds", "Segmentos y nodos", "Сегменты и узлы", "Segmentos e nós", "路段和节点", "구간 및 노드" },
        };
    }
}
