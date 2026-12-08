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
            // --- Wybór limitów (Wybor.cs) ---
            ["wybor_grupa"] = new[] { "Which limits to raise", "Które limity podnosić", "Welche Limits erhöht werden", "Limites à augmenter", "Qué límites aumentar", "Какие лимиты повышать", "Quais limites aumentar", "要提高哪些上限", "올릴 한도 선택" },
            ["wybor_opis"] = new[] {
                "Changes take effect after restarting the game. A city saved with a raised limit needs that limit to load – if it is off, the mod tells you which limits to turn on instead of loading the city. Turning a limit off does not shrink a city that already uses it.",
                "Zmiany działają po ponownym uruchomieniu gry. Miasto zapisane z podniesionym limitem potrzebuje go do wczytania – gdy jest wyłączony, mod zamiast wczytywać miasto powie, które limity włączyć. Wyłączenie limitu nie zmniejsza miasta, które już go używa.",
                "Änderungen wirken nach einem Neustart des Spiels. Eine mit erhöhtem Limit gespeicherte Stadt braucht dieses Limit zum Laden – ist es aus, sagt der Mod, welche Limits einzuschalten sind, statt die Stadt zu laden. Ein Limit auszuschalten verkleinert keine Stadt, die es bereits nutzt.",
                "Les changements prennent effet après le redémarrage du jeu. Une ville sauvegardée avec une limite augmentée en a besoin pour se charger – si elle est désactivée, le mod indique quelles limites activer au lieu de charger la ville. Désactiver une limite ne réduit pas une ville qui l'utilise déjà.",
                "Los cambios se aplican al reiniciar el juego. Una ciudad guardada con un límite aumentado lo necesita para cargarse: si está desactivado, el mod te dice qué límites activar en lugar de cargar la ciudad. Desactivar un límite no reduce una ciudad que ya lo usa.",
                "Изменения действуют после перезапуска игры. Городу, сохранённому с повышенным лимитом, этот лимит нужен для загрузки – если он выключен, мод вместо загрузки скажет, какие лимиты включить. Выключение лимита не уменьшает город, который уже его использует.",
                "As mudanças valem após reiniciar o jogo. Uma cidade salva com um limite aumentado precisa dele para carregar – se estiver desligado, o mod diz quais limites ligar em vez de carregar a cidade. Desligar um limite não reduz uma cidade que já o usa.",
                "更改在重启游戏后生效。用提高的上限保存的城市需要该上限才能加载——如果它被关闭，模组会提示需要开启哪些上限，而不是加载城市。关闭上限不会缩小已经在使用它的城市。",
                "변경 사항은 게임을 다시 시작한 후 적용됩니다. 높인 한도로 저장된 도시는 불러오려면 그 한도가 필요합니다 – 꺼져 있으면 모드가 도시를 불러오는 대신 켜야 할 한도를 알려 줍니다. 한도를 꺼도 이미 사용 중인 도시가 줄어들지는 않습니다." },
            ["wybor_budynki"] = new[] { "Buildings", "Budynki", "Gebäude", "Bâtiments", "Edificios", "Здания", "Edifícios", "建筑", "건물" },
            ["wybor_drogi"] = new[] { "Roads & rails (segments, nodes, lanes)", "Drogi i tory (odcinki, węzły, pasy ruchu)", "Straßen & Gleise (Segmente, Knoten, Spuren)", "Routes et voies (segments, nœuds, voies)", "Vías (segmentos, nodos, carriles)", "Дороги и пути (сегменты, узлы, полосы)", "Vias (segmentos, nós, faixas)", "道路与轨道（路段、节点、车道）", "도로 및 철도 (구간, 노드, 차선)" },
            ["wybor_pojazdy"] = new[] { "Moving vehicles", "Pojazdy w ruchu", "Fahrende Fahrzeuge", "Véhicules en circulation", "Vehículos en marcha", "Транспорт в движении", "Veículos em movimento", "行驶车辆", "운행 차량" },
            ["wybor_zaparkowane"] = new[] { "Parked vehicles", "Pojazdy zaparkowane", "Geparkte Fahrzeuge", "Véhicules garés", "Vehículos aparcados", "Припаркованный транспорт", "Veículos estacionados", "停放车辆", "주차 차량" },
            ["wybor_mieszkancy"] = new[] { "Citizens and citizen units", "Mieszkańcy i jednostki mieszkańców", "Bürger und Bürgereinheiten", "Citoyens et unités de citoyens", "Ciudadanos y unidades de ciudadanos", "Жители и ячейки жителей", "Cidadãos e unidades de cidadãos", "市民与市民单元", "시민 및 시민 단위" },
            ["wybor_postacie"] = new[] { "Moving citizens – Citizen Instances (full mode only)", "Postacie w ruchu – Citizen Instances (tylko pełny tryb)", "Bürger unterwegs – Citizen Instances (nur Vollmodus)", "Citoyens en déplacement – Citizen Instances (mode complet uniquement)", "Ciudadanos en movimiento – Citizen Instances (solo modo completo)", "Жители в пути – Citizen Instances (только полный режим)", "Cidadãos em movimento – Citizen Instances (só modo completo)", "移动中的市民 – Citizen Instances（仅完整模式）", "이동 중인 시민 – Citizen Instances (전체 모드 전용)" },
            ["wybor_sciezki"] = new[] { "Path units (pathfinding)", "Ścieżki (wyznaczanie tras)", "Pfadeinheiten (Routensuche)", "Unités de chemin (itinéraires)", "Unidades de ruta (búsqueda de rutas)", "Пути (поиск маршрутов)", "Unidades de caminho (rotas)", "寻路单元", "경로 단위 (경로 탐색)" },
            ["wybor_drzewa"] = new[] { "Trees", "Drzewa", "Bäume", "Arbres", "Árboles", "Деревья", "Árvores", "树木", "나무" },
            ["wybor_propy"] = new[] { "Props (full mode only)", "Obiekty dekoracyjne (tylko pełny tryb)", "Requisiten (nur Vollmodus)", "Accessoires (mode complet uniquement)", "Objetos decorativos (solo modo completo)", "Объекты декора (только полный режим)", "Objetos decorativos (só modo completo)", "道具（仅完整模式）", "소품 (전체 모드 전용)" },
            ["wybor_linie"] = new[] { "Public transport lines (full mode only)", "Linie transportu publicznego (tylko pełny tryb)", "ÖPNV-Linien (nur Vollmodus)", "Lignes de transport public (mode complet uniquement)", "Líneas de transporte público (solo modo completo)", "Линии общественного транспорта (только полный режим)", "Linhas de transporte público (só modo completo)", "公共交通线路（仅完整模式）", "대중교통 노선 (전체 모드 전용)" },
            ["wybor_budynki_opis"] = new[] { "Own switch – the building limit does not depend on the others.", "Osobny przełącznik – limit budynków nie zależy od innych.", "Eigener Schalter – das Gebäudelimit hängt von keinem anderen ab.", "Interrupteur séparé – la limite des bâtiments ne dépend pas des autres.", "Interruptor propio: el límite de edificios no depende de los demás.", "Отдельный переключатель – лимит зданий не зависит от других.", "Interruptor próprio – o limite de edifícios não depende dos outros.", "独立开关——建筑上限不依赖其他上限。", "개별 스위치 – 건물 한도는 다른 한도와 무관합니다." },
            ["wybor_drogi_opis"] = new[] {
                "One switch for segments, nodes and lanes: every road piece needs its nodes and lanes, so more roads without more lanes could not be built.",
                "Jeden przełącznik dla odcinków, węzłów i pasów ruchu: każdy kawałek drogi potrzebuje swoich węzłów i pasów, więc więcej dróg bez więcej pasów nie dałoby się zbudować.",
                "Ein Schalter für Segmente, Knoten und Spuren: Jedes Straßenstück braucht seine Knoten und Spuren – mehr Straßen ohne mehr Spuren ließen sich nicht bauen.",
                "Un seul interrupteur pour segments, nœuds et voies : chaque tronçon de route a besoin de ses nœuds et voies, plus de routes sans plus de voies ne pourraient pas être construites.",
                "Un interruptor para segmentos, nodos y carriles: cada tramo de vía necesita sus nodos y carriles, así que más vías sin más carriles no se podrían construir.",
                "Один переключатель для сегментов, узлов и полос: каждому участку дороги нужны свои узлы и полосы, поэтому больше дорог без большего числа полос построить нельзя.",
                "Um interruptor para segmentos, nós e faixas: cada trecho de via precisa dos seus nós e faixas, então mais vias sem mais faixas não poderiam ser construídas.",
                "路段、节点和车道共用一个开关：每段道路都需要自己的节点和车道，只增加道路而不增加车道将无法建造。",
                "구간, 노드, 차선은 하나의 스위치: 도로 조각마다 노드와 차선이 필요하므로 차선 없이 도로만 늘리면 지을 수 없습니다." },
            ["wybor_pojazdy_opis"] = new[] {
                "Own switch – vehicles driving on the map (cars, trucks, buses, trains…). Game limit 16 384. In full mode always raised (the patch converts their numbers).",
                "Osobny przełącznik – pojazdy jeżdżące po mapie (auta, ciężarówki, autobusy, pociągi…). Limit gry 16 384. W pełnym trybie zawsze podniesiony (łatka przerabia ich numery).",
                "Eigener Schalter – Fahrzeuge, die auf der Karte fahren (Autos, Lkw, Busse, Züge…). Spiellimit 16 384. Im Vollmodus immer erhöht (der Patch wandelt ihre Nummern um).",
                "Interrupteur séparé – véhicules qui roulent sur la carte (voitures, camions, bus, trains…). Limite du jeu 16 384. En mode complet toujours augmentée (le patch convertit leurs numéros).",
                "Interruptor propio: vehículos que circulan por el mapa (coches, camiones, autobuses, trenes…). Límite del juego 16 384. En modo completo siempre aumentado (el parche convierte sus números).",
                "Отдельный переключатель – транспорт, который едет по карте (машины, грузовики, автобусы, поезда…). Лимит игры 16 384. В полном режиме всегда повышен (патч переделывает их номера).",
                "Interruptor próprio – veículos circulando no mapa (carros, caminhões, ônibus, trens…). Limite do jogo 16 384. No modo completo sempre aumentado (o patch converte os números).",
                "独立开关——在地图上行驶的车辆（汽车、卡车、公交车、火车……）。游戏上限 16 384。完整模式下始终提高（补丁会转换其编号）。",
                "개별 스위치 – 지도 위를 달리는 차량(자동차, 트럭, 버스, 기차…). 게임 한도 16 384. 전체 모드에서는 항상 올라감 (패치가 번호를 변환)." },
            ["wybor_zaparkowane_opis"] = new[] {
                "Own switch – cars parked on streets and in parking lots. Game limit 32 768 – a separate table from moving vehicles. In full mode always raised (the patch converts their numbers).",
                "Osobny przełącznik – auta zaparkowane na ulicach i parkingach. Limit gry 32 768 – to osobna tablica niż pojazdy w ruchu. W pełnym trybie zawsze podniesiony (łatka przerabia ich numery).",
                "Eigener Schalter – an Straßen und auf Parkplätzen geparkte Autos. Spiellimit 32 768 – eine eigene Tabelle, getrennt von fahrenden Fahrzeugen. Im Vollmodus immer erhöht (der Patch wandelt ihre Nummern um).",
                "Interrupteur séparé – voitures garées dans les rues et sur les parkings. Limite du jeu 32 768 – une table distincte de celle des véhicules en circulation. En mode complet toujours augmentée (le patch convertit leurs numéros).",
                "Interruptor propio: coches aparcados en calles y aparcamientos. Límite del juego 32 768, una tabla distinta de la de vehículos en marcha. En modo completo siempre aumentado (el parche convierte sus números).",
                "Отдельный переключатель – машины, припаркованные на улицах и парковках. Лимит игры 32 768 – отдельная таблица, не та, что у транспорта в движении. В полном режиме всегда повышен (патч переделывает их номера).",
                "Interruptor próprio – carros estacionados nas ruas e estacionamentos. Limite do jogo 32 768 – uma tabela separada da dos veículos em movimento. No modo completo sempre aumentado (o patch converte os números).",
                "独立开关——停在街道和停车场的汽车。游戏上限 32 768，与行驶车辆是不同的表。完整模式下始终提高（补丁会转换其编号）。",
                "개별 스위치 – 거리와 주차장에 주차된 차. 게임 한도 32 768 – 운행 차량과 별개의 표입니다. 전체 모드에서는 항상 올라감 (패치가 번호를 변환)." },
            ["wybor_mieszkancy_opis"] = new[] {
                "One switch for citizens and citizen units: units are the citizens' places in homes, workplaces and vehicles – more citizens without more units would have nowhere to live.",
                "Jeden przełącznik dla mieszkańców i jednostek: jednostki to miejsca mieszkańców w domach, pracy i pojazdach – więcej mieszkańców bez więcej jednostek nie miałoby gdzie mieszkać.",
                "Ein Schalter für Bürger und Bürgereinheiten: Einheiten sind die Plätze der Bürger in Wohnungen, Arbeitsstätten und Fahrzeugen – mehr Bürger ohne mehr Einheiten hätten keinen Wohnplatz.",
                "Un seul interrupteur pour citoyens et unités : les unités sont les places des citoyens dans les logements, lieux de travail et véhicules – plus de citoyens sans plus d'unités n'auraient nulle part où vivre.",
                "Un interruptor para ciudadanos y unidades: las unidades son los sitios de los ciudadanos en casas, trabajos y vehículos; más ciudadanos sin más unidades no tendrían dónde vivir.",
                "Один переключатель для жителей и ячеек: ячейки – это места жителей в домах, на работе и в транспорте; больше жителей без большего числа ячеек негде было бы жить.",
                "Um interruptor para cidadãos e unidades: unidades são os lugares dos cidadãos em casas, trabalhos e veículos – mais cidadãos sem mais unidades não teriam onde morar.",
                "市民和市民单元共用一个开关：单元是市民在住宅、工作场所和车辆中的位置——只增加市民而不增加单元，他们将无处居住。",
                "시민과 시민 단위는 하나의 스위치: 단위는 집, 직장, 차량에서 시민이 차지하는 자리입니다 – 단위 없이 시민만 늘면 살 곳이 없습니다." },
            ["wybor_postacie_opis"] = new[] {
                "Own switch – people and animals that are out on the map at the same moment (walking, waiting, riding). Does not depend on other limits; works only in full mode (their numbers must be converted).",
                "Osobny przełącznik – ludzie i zwierzęta, którzy w tej chwili są na mapie (idą, czekają, jadą). Nie zależy od innych limitów; działa tylko w pełnym trybie (ich numery trzeba przerobić).",
                "Eigener Schalter – Menschen und Tiere, die gerade auf der Karte unterwegs sind (gehen, warten, fahren). Hängt von keinem anderen Limit ab; nur im Vollmodus (ihre Nummern müssen umgewandelt werden).",
                "Interrupteur séparé – personnes et animaux présents sur la carte à cet instant (à pied, en attente, en trajet). Ne dépend d'aucune autre limite ; uniquement en mode complet (leurs numéros doivent être convertis).",
                "Interruptor propio: personas y animales que están en el mapa en ese momento (caminando, esperando, viajando). No depende de otros límites; solo en modo completo (hay que convertir sus números).",
                "Отдельный переключатель – люди и животные, которые сейчас на карте (идут, ждут, едут). Не зависит от других лимитов; только в полном режиме (их номера нужно переделать).",
                "Interruptor próprio – pessoas e animais que estão no mapa neste momento (andando, esperando, viajando). Não depende de outros limites; só no modo completo (os números precisam ser convertidos).",
                "独立开关——此刻在地图上的人和动物（步行、等待、乘车）。不依赖其他上限；仅在完整模式下有效（需要转换其编号）。",
                "개별 스위치 – 지금 지도 위에 있는 사람과 동물(걷기, 대기, 이동). 다른 한도와 무관하며 전체 모드에서만 작동 (번호 변환 필요)." },
            ["wybor_sciezki_opis"] = new[] {
                "Own switch – routes calculated for vehicles and pedestrians. Off in a big city = more \"route not found\" problems.",
                "Osobny przełącznik – trasy wyznaczane dla pojazdów i pieszych. Wyłączony w dużym mieście = więcej problemów „nie znaleziono trasy”.",
                "Eigener Schalter – Routen für Fahrzeuge und Fußgänger. Aus in einer großen Stadt = mehr „Route nicht gefunden“.",
                "Interrupteur séparé – itinéraires calculés pour véhicules et piétons. Désactivé dans une grande ville = plus de « itinéraire introuvable ».",
                "Interruptor propio: rutas calculadas para vehículos y peatones. Desactivado en una ciudad grande = más «ruta no encontrada».",
                "Отдельный переключатель – маршруты для транспорта и пешеходов. Выключен в большом городе = больше «маршрут не найден».",
                "Interruptor próprio – rotas calculadas para veículos e pedestres. Desligado numa cidade grande = mais \"rota não encontrada\".",
                "独立开关——为车辆和行人计算的路线。大城市中关闭 = 更多“找不到路线”问题。",
                "개별 스위치 – 차량과 보행자의 경로 계산. 큰 도시에서 끄면 \"경로를 찾을 수 없음\" 문제가 늘어납니다." },
            ["wybor_drzewa_opis"] = new[] { "Own switch – trees do not depend on other limits.", "Osobny przełącznik – drzewa nie zależą od innych limitów.", "Eigener Schalter – Bäume hängen von keinem anderen Limit ab.", "Interrupteur séparé – les arbres ne dépendent pas des autres limites.", "Interruptor propio: los árboles no dependen de otros límites.", "Отдельный переключатель – деревья не зависят от других лимитов.", "Interruptor próprio – árvores não dependem de outros limites.", "独立开关——树木不依赖其他上限。", "개별 스위치 – 나무는 다른 한도와 무관합니다." },
            ["wybor_propy_opis"] = new[] { "Own switch – works only in full mode (prop numbers must be converted).", "Osobny przełącznik – działa tylko w pełnym trybie (numery obiektów trzeba przerobić).", "Eigener Schalter – nur im Vollmodus (Requisitennummern müssen umgewandelt werden).", "Interrupteur séparé – uniquement en mode complet (les numéros des accessoires doivent être convertis).", "Interruptor propio: solo en modo completo (hay que convertir los números de los objetos).", "Отдельный переключатель – только в полном режиме (номера объектов нужно переделать).", "Interruptor próprio – só no modo completo (os números dos objetos precisam ser convertidos).", "独立开关——仅在完整模式下有效（需要转换道具编号）。", "개별 스위치 – 전체 모드에서만 작동 (소품 번호 변환 필요)." },
            ["wybor_linie_opis"] = new[] { "Own switch – works only in full mode.", "Osobny przełącznik – działa tylko w pełnym trybie.", "Eigener Schalter – nur im Vollmodus.", "Interrupteur séparé – uniquement en mode complet.", "Interruptor propio: solo en modo completo.", "Отдельный переключатель – только в полном режиме.", "Interruptor próprio – só no modo completo.", "独立开关——仅在完整模式下有效。", "개별 스위치 – 전체 모드에서만 작동." },
            ["wybor_zablokowane"] = new[] {
                "In full mode buildings, roads and vehicles are always raised – the patch converts their numbers in the game and in other mods (e.g. TM:PE), so the game arrays must have the new sizes.",
                "W pełnym trybie budynki, drogi i pojazdy są zawsze podniesione – łatka przerabia ich numery w grze i w innych modach (np. TM:PE), więc tablice gry muszą mieć nowe rozmiary.",
                "Im Vollmodus sind Gebäude, Straßen und Fahrzeuge immer erhöht – der Patch wandelt ihre Nummern im Spiel und in anderen Mods (z. B. TM:PE) um, daher müssen die Spieltabellen die neuen Größen haben.",
                "En mode complet, bâtiments, routes et véhicules sont toujours augmentés – le patch convertit leurs numéros dans le jeu et dans d'autres mods (ex. TM:PE), les tableaux du jeu doivent donc avoir les nouvelles tailles.",
                "En modo completo, edificios, vías y vehículos siempre están aumentados: el parche convierte sus números en el juego y en otros mods (p. ej. TM:PE), así que las tablas del juego deben tener los nuevos tamaños.",
                "В полном режиме здания, дороги и транспорт всегда повышены – патч переделывает их номера в игре и в других модах (например, TM:PE), поэтому массивы игры должны иметь новые размеры.",
                "No modo completo, edifícios, vias e veículos estão sempre aumentados – o patch converte os números deles no jogo e em outros mods (ex. TM:PE), então as tabelas do jogo precisam dos novos tamanhos.",
                "完整模式下建筑、道路和车辆始终提高——补丁会转换它们在游戏和其他模组（如 TM:PE）中的编号，因此游戏数组必须使用新的大小。",
                "전체 모드에서는 건물, 도로, 차량이 항상 높아집니다 – 패치가 게임과 다른 모드(예: TM:PE)의 번호를 변환하므로 게임 배열이 새 크기여야 합니다." },
            ["wybor_zawsze"] = new[] { "locked in full mode: the patch converts their IDs in the game and in other mods, so this limit can't be turned off", "zablokowane w pełnym trybie: łatka przerabia ich numery w grze i w innych modach, więc tego limitu nie da się wyłączyć", "im Vollmodus gesperrt: der Patch wandelt ihre Nummern im Spiel und in anderen Mods um, daher lässt sich dieses Limit nicht abschalten", "verrouillé en mode complet : le patch convertit leurs numéros dans le jeu et les autres mods, cette limite ne peut donc pas être désactivée", "bloqueado en modo completo: el parche convierte sus números en el juego y en otros mods, así que este límite no se puede desactivar", "заблокировано в полном режиме: патч переделывает их номера в игре и других модах, поэтому этот лимит нельзя отключить", "bloqueado no modo completo: o patch converte os números no jogo e em outros mods, então este limite não pode ser desligado", "完整模式下锁定：补丁会转换它们在游戏和其他模组中的编号，因此无法关闭此上限", "전체 모드에서 잠김: 패치가 게임과 다른 모드의 번호를 변환하므로 이 한도는 끌 수 없습니다" },
            ["wybor_restart"] = new[] {
                "Limit selection saved. It takes effect after you restart the game.",
                "Wybór limitów zapisany. Zadziała po ponownym uruchomieniu gry.",
                "Limitauswahl gespeichert. Sie wirkt nach einem Neustart des Spiels.",
                "Choix des limites enregistré. Il prend effet après le redémarrage du jeu.",
                "Selección de límites guardada. Se aplicará al reiniciar el juego.",
                "Выбор лимитов сохранён. Он заработает после перезапуска игры.",
                "Seleção de limites salva. Vale após reiniciar o jogo.",
                "上限选择已保存。重启游戏后生效。",
                "한도 선택이 저장되었습니다. 게임을 다시 시작하면 적용됩니다." },
            // {0} = nazwa grupy
            ["uwaga_wylaczony"] = new[] { "{0}: unchanged – turned off in the mod options.", "{0}: bez zmian – wyłączone w opcjach moda.", "{0}: unverändert – in den Mod-Optionen ausgeschaltet.", "{0} : inchangé – désactivé dans les options du mod.", "{0}: sin cambios – desactivado en las opciones del mod.", "{0}: без изменений – выключено в настройках мода.", "{0}: inalterado – desligado nas opções do mod.", "{0}：未改变——已在模组选项中关闭。", "{0}: 변경 없음 – 모드 옵션에서 꺼짐." },
            // {0} = lista grup (każda w osobnym wierszu)
            ["blad_wybor"] = new[] {
                "This city was saved with raised limits that are now turned off in the Limit Changer options:\n{0}\n\nTurn them on in Options → Limit Changer and restart the game, then load the city again. The save file was not changed.",
                "To miasto zapisano z podniesionymi limitami, które są teraz wyłączone w opcjach Limit Changera:\n{0}\n\nWłącz je w Opcje → Limit Changer i uruchom grę ponownie, potem wczytaj miasto jeszcze raz. Plik zapisu nie został zmieniony.",
                "Diese Stadt wurde mit erhöhten Limits gespeichert, die jetzt in den Limit-Changer-Optionen ausgeschaltet sind:\n{0}\n\nSchalte sie unter Optionen → Limit Changer ein, starte das Spiel neu und lade die Stadt erneut. Der Spielstand wurde nicht verändert.",
                "Cette ville a été sauvegardée avec des limites augmentées qui sont maintenant désactivées dans les options de Limit Changer :\n{0}\n\nActivez-les dans Options → Limit Changer, redémarrez le jeu puis rechargez la ville. La sauvegarde n'a pas été modifiée.",
                "Esta ciudad se guardó con límites aumentados que ahora están desactivados en las opciones de Limit Changer:\n{0}\n\nActívalos en Opciones → Limit Changer, reinicia el juego y vuelve a cargar la ciudad. La partida guardada no se ha modificado.",
                "Этот город сохранён с повышенными лимитами, которые сейчас выключены в настройках Limit Changer:\n{0}\n\nВключите их в Настройки → Limit Changer, перезапустите игру и загрузите город снова. Файл сохранения не изменён.",
                "Esta cidade foi salva com limites aumentados que agora estão desligados nas opções do Limit Changer:\n{0}\n\nLigue-os em Opções → Limit Changer, reinicie o jogo e carregue a cidade de novo. O arquivo salvo não foi alterado.",
                "该城市保存时使用了提高的上限，而这些上限现在已在 Limit Changer 选项中关闭：\n{0}\n\n请在 选项 → Limit Changer 中开启它们并重启游戏，然后重新加载城市。存档文件未被更改。",
                "이 도시는 지금 Limit Changer 옵션에서 꺼져 있는 높인 한도로 저장되었습니다:\n{0}\n\n옵션 → Limit Changer에서 켜고 게임을 다시 시작한 뒤 도시를 다시 불러오세요. 저장 파일은 변경되지 않았습니다." },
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
                "• New: choose which limits to raise – Options → Limit Changer → Which limits to raise. Each switch has a short note why some limits share one switch (e.g. roads = segments + nodes + lanes). Changes apply after restarting the game. In full mode buildings, roads and vehicles always stay raised, because the patch changes their IDs in the game and in other mods.\n• New: before loading a city Limit Changer checks which raised limits it was saved with. If one of them is now turned off, loading stops with a list of limits to turn on, instead of the game loading objects above its limit and breaking the city. The save file is not changed.\n• Limit Changer messages now use the green NerdTV window instead of the game's grey error window.\n• Intersection Marking Tool no longer shows \"errors while loading the mod\" in basic mode. Cause: IMT 1.15 has variable numbers from game 1.21.1 hard-coded, and they moved in 1.21.2, so its patch was invalid. Fix: Limit Changer corrects these numbers in memory (IMT files are not changed); in full mode this was already done.\n• Full mode + Light and Shade: cars no longer flicker. Cause: Light and Shade keeps car light data in tables sized for 65 536 vehicles; in full mode vehicle numbers go up to 262 144, so it threw an error and the game stopped drawing cars in that frame. Fix: Limit Changer sizes those tables to the vehicle limit in memory (Light and Shade files untouched).",
                "• Nowość: wybór, które limity podnosić – Opcje → Limit Changer → Które limity podnosić. Przy każdym przełączniku jest krótki opis, dlaczego niektóre limity mają wspólny przełącznik (np. drogi = odcinki + węzły + pasy). Zmiany działają po ponownym uruchomieniu gry. W pełnym trybie budynki, drogi i pojazdy są zawsze podniesione, bo łatka zmienia ich numery w grze i w innych modach.\n• Nowość: przed wczytaniem miasta Limit Changer sprawdza, z jakimi podniesionymi limitami zostało zapisane. Jeśli któryś jest teraz wyłączony, wczytywanie się zatrzymuje i pojawia się lista limitów do włączenia – zamiast tego gra wczytałaby obiekty ponad swój limit i miasto by się popsuło. Plik zapisu nie jest zmieniany.\n• Komunikaty Limit Changera mają teraz zielone okno NerdTV zamiast szarego okna błędu z gry.\n• Intersection Marking Tool nie pokazuje już „błędów podczas ładowania moda” w trybie podstawowym. Przyczyna: IMT 1.15 ma na sztywno numery zmiennych z gry 1.21.1, a w 1.21.2 się przesunęły, więc jego łatka była błędna. Poprawka: Limit Changer poprawia te numery w pamięci (pliki IMT nie są zmieniane); w pełnym trybie działo się to już wcześniej.\n• Pełny tryb + Light and Shade: auta już nie migają. Przyczyna: Light and Shade trzyma dane świateł aut w tablicach na 65 536 pojazdów, a w pełnym trybie numery pojazdów sięgają 262 144 – mod rzucał błąd i gra przerywała rysowanie aut w danej klatce. Poprawka: Limit Changer w pamięci dopasowuje te tablice do limitu pojazdów (pliki Light and Shade bez zmian).",
                "• Neu: Wähle, welche Limits erhöht werden – Optionen → Limit Changer → Welche Limits erhöht werden. Jeder Schalter erklärt kurz, warum manche Limits einen gemeinsamen Schalter haben (z. B. Straßen = Segmente + Knoten + Spuren). Änderungen gelten nach einem Neustart des Spiels. Im Vollmodus bleiben Gebäude, Straßen und Fahrzeuge immer erhöht, weil der Patch ihre Nummern im Spiel und in anderen Mods ändert.\n• Neu: Vor dem Laden einer Stadt prüft Limit Changer, mit welchen erhöhten Limits sie gespeichert wurde. Ist eines davon jetzt ausgeschaltet, stoppt das Laden mit einer Liste der einzuschaltenden Limits – statt dass das Spiel Objekte über seinem Limit lädt und die Stadt beschädigt. Der Spielstand wird nicht verändert.\n• Meldungen von Limit Changer erscheinen jetzt im grünen NerdTV-Fenster statt im grauen Fehlerfenster des Spiels.\n• Intersection Marking Tool zeigt im Basismodus keine „Fehler beim Laden des Mods“ mehr. Ursache: IMT 1.15 enthält fest die Variablennummern aus Spielversion 1.21.1, die sich in 1.21.2 verschoben haben – sein Patch war ungültig. Lösung: Limit Changer korrigiert diese Nummern im Speicher (IMT-Dateien bleiben unverändert); im Vollmodus geschah das schon.\n• Vollmodus + Light and Shade: Autos flackern nicht mehr. Ursache: Light and Shade speichert Lichtdaten der Autos in Tabellen für 65 536 Fahrzeuge; im Vollmodus reichen Fahrzeugnummern bis 262 144, daher warf es einen Fehler und das Spiel brach das Zeichnen der Autos im Frame ab. Lösung: Limit Changer passt diese Tabellen im Speicher an das Fahrzeuglimit an (Dateien von Light and Shade unverändert).",
                "• Nouveau : choisissez quelles limites augmenter – Options → Limit Changer → Limites à augmenter. Chaque case explique brièvement pourquoi certaines limites partagent une case (p. ex. routes = segments + nœuds + voies). Les changements s'appliquent après le redémarrage du jeu. En mode complet, bâtiments, routes et véhicules restent toujours augmentés, car le patch change leurs numéros dans le jeu et les autres mods.\n• Nouveau : avant de charger une ville, Limit Changer vérifie avec quelles limites augmentées elle a été sauvegardée. Si l'une d'elles est désactivée, le chargement s'arrête avec la liste des limites à activer – au lieu que le jeu charge des objets au-delà de sa limite et abîme la ville. La sauvegarde n'est pas modifiée.\n• Les messages de Limit Changer utilisent maintenant la fenêtre verte NerdTV au lieu de la fenêtre d'erreur grise du jeu.\n• Intersection Marking Tool n'affiche plus « erreurs lors du chargement du mod » en mode de base. Cause : IMT 1.15 contient en dur les numéros de variables du jeu 1.21.1, décalés en 1.21.2, donc son patch était invalide. Correction : Limit Changer corrige ces numéros en mémoire (les fichiers d'IMT ne sont pas modifiés) ; en mode complet c'était déjà le cas.\n• Mode complet + Light and Shade : les voitures ne clignotent plus. Cause : Light and Shade stocke les feux des voitures dans des tables pour 65 536 véhicules ; en mode complet les numéros vont jusqu'à 262 144, d'où une erreur qui interrompait l'affichage des voitures dans l'image. Correction : Limit Changer adapte ces tables à la limite de véhicules en mémoire (fichiers de Light and Shade inchangés).",
                "• Nuevo: elige qué límites aumentar – Opciones → Limit Changer → Qué límites aumentar. Cada interruptor explica brevemente por qué algunos límites comparten interruptor (p. ej. carreteras = segmentos + nodos + carriles). Los cambios se aplican al reiniciar el juego. En modo completo, edificios, carreteras y vehículos siempre se mantienen aumentados, porque el parche cambia sus números en el juego y en otros mods.\n• Nuevo: antes de cargar una ciudad, Limit Changer comprueba con qué límites aumentados se guardó. Si alguno está ahora desactivado, la carga se detiene con la lista de límites que hay que activar, en lugar de que el juego cargue objetos por encima de su límite y estropee la ciudad. La partida guardada no se modifica.\n• Los mensajes de Limit Changer usan ahora la ventana verde de NerdTV en lugar de la ventana de error gris del juego.\n• Intersection Marking Tool ya no muestra «errores al cargar el mod» en modo básico. Causa: IMT 1.15 tiene fijos los números de variables del juego 1.21.1, que cambiaron en 1.21.2, así que su parche era inválido. Solución: Limit Changer corrige esos números en memoria (los archivos de IMT no se modifican); en modo completo ya se hacía.\n• Modo completo + Light and Shade: los coches ya no parpadean. Causa: Light and Shade guarda las luces de los coches en tablas para 65 536 vehículos; en modo completo los números llegan a 262 144, así que lanzaba un error y el juego dejaba de dibujar coches en ese fotograma. Solución: Limit Changer ajusta esas tablas al límite de vehículos en memoria (archivos de Light and Shade sin cambios).",
                "• Новое: выбор, какие лимиты повышать – Настройки → Limit Changer → Какие лимиты повышать. У каждого переключателя есть пояснение, почему некоторые лимиты делят один переключатель (например, дороги = сегменты + узлы + полосы). Изменения действуют после перезапуска игры. В полном режиме здания, дороги и транспорт всегда повышены, потому что патч меняет их номера в игре и в других модах.\n• Новое: перед загрузкой города Limit Changer проверяет, с какими повышенными лимитами он сохранён. Если какой-то из них сейчас выключен, загрузка останавливается со списком лимитов, которые нужно включить, – вместо того чтобы игра загрузила объекты сверх своего лимита и испортила город. Файл сохранения не меняется.\n• Сообщения Limit Changer теперь в зелёном окне NerdTV вместо серого окна ошибки игры.\n• Intersection Marking Tool больше не показывает «ошибки при загрузке мода» в базовом режиме. Причина: в IMT 1.15 жёстко заданы номера переменных из игры 1.21.1, а в 1.21.2 они сдвинулись, поэтому его патч был неверным. Исправление: Limit Changer исправляет эти номера в памяти (файлы IMT не меняются); в полном режиме это уже делалось.\n• Полный режим + Light and Shade: машины больше не мерцают. Причина: Light and Shade хранит данные фар в таблицах на 65 536 машин; в полном режиме номера машин доходят до 262 144, мод выдавал ошибку, и игра прерывала отрисовку машин в кадре. Исправление: Limit Changer в памяти подгоняет эти таблицы под лимит транспорта (файлы Light and Shade не меняются).",
                "• Novo: escolha quais limites aumentar – Opções → Limit Changer → Quais limites aumentar. Cada opção explica por que alguns limites dividem a mesma opção (ex.: vias = segmentos + nós + faixas). As mudanças valem após reiniciar o jogo. No modo completo, edifícios, vias e veículos ficam sempre aumentados, porque o patch muda os números deles no jogo e em outros mods.\n• Novo: antes de carregar uma cidade, o Limit Changer verifica com quais limites aumentados ela foi salva. Se algum estiver desligado agora, o carregamento para com a lista de limites a ligar, em vez de o jogo carregar objetos acima do limite e estragar a cidade. O arquivo salvo não é alterado.\n• As mensagens do Limit Changer agora usam a janela verde NerdTV em vez da janela de erro cinza do jogo.\n• O Intersection Marking Tool não mostra mais \"erros ao carregar o mod\" no modo básico. Causa: o IMT 1.15 tem fixos os números de variáveis do jogo 1.21.1, que mudaram na 1.21.2, então o patch dele era inválido. Correção: o Limit Changer corrige esses números na memória (os arquivos do IMT não são alterados); no modo completo isso já era feito.\n• Modo completo + Light and Shade: os carros não piscam mais. Causa: o Light and Shade guarda as luzes dos carros em tabelas para 65 536 veículos; no modo completo os números vão até 262 144, então dava erro e o jogo parava de desenhar carros naquele quadro. Correção: o Limit Changer ajusta essas tabelas ao limite de veículos na memória (arquivos do Light and Shade intactos).",
                "• 新功能：选择要提高哪些上限 – 选项 → Limit Changer → 要提高哪些上限。每个开关都有简短说明，解释为什么有些上限共用一个开关（例如道路 = 路段 + 节点 + 车道）。更改在重启游戏后生效。完整模式下建筑、道路和车辆始终保持提高，因为补丁会修改它们在游戏和其他模组中的编号。\n• 新功能：加载城市前，Limit Changer 会检查它保存时使用了哪些提高的上限。如果其中某项现在已关闭，加载会停止并列出需要打开的上限，而不是让游戏加载超出上限的对象并损坏城市。存档文件不会被修改。\n• Limit Changer 的消息现在使用绿色的 NerdTV 窗口，而不是游戏的灰色错误窗口。\n• 基础模式下 Intersection Marking Tool 不再显示“加载模组时出错”。原因：IMT 1.15 写死了游戏 1.21.1 的变量编号，而 1.21.2 中编号已变化，导致其补丁无效。修复：Limit Changer 在内存中修正这些编号（不修改 IMT 文件）；完整模式下此前已这样处理。\n• 完整模式 + Light and Shade：车辆不再闪烁。原因：Light and Shade 用按 65 536 辆车设计的表保存车灯数据；完整模式下车辆编号可达 262 144，导致报错，游戏在该帧中断绘制车辆。修复：Limit Changer 在内存中把这些表调整为车辆上限（不修改 Light and Shade 文件）。",
                "• 신규: 올릴 한도 선택 – 옵션 → Limit Changer → 올릴 한도 선택. 각 스위치에는 일부 한도가 왜 스위치를 함께 쓰는지 짧은 설명이 있습니다(예: 도로 = 세그먼트 + 노드 + 차선). 변경 사항은 게임을 다시 시작한 뒤 적용됩니다. 전체 모드에서는 건물, 도로, 차량이 항상 올라간 상태로 유지됩니다. 패치가 게임과 다른 모드에서 이들의 번호를 바꾸기 때문입니다.\n• 신규: 도시를 불러오기 전에 Limit Changer가 어떤 올린 한도로 저장되었는지 확인합니다. 그중 하나가 지금 꺼져 있으면, 게임이 한도를 넘는 오브젝트를 불러와 도시가 망가지는 대신 불러오기를 멈추고 켜야 할 한도 목록을 보여 줍니다. 저장 파일은 바뀌지 않습니다.\n• Limit Changer 메시지가 이제 게임의 회색 오류 창 대신 초록색 NerdTV 창으로 표시됩니다.\n• 기본 모드에서 Intersection Marking Tool이 더 이상 \"모드 로딩 중 오류\"를 표시하지 않습니다. 원인: IMT 1.15에는 게임 1.21.1의 변수 번호가 고정되어 있는데 1.21.2에서 바뀌어 패치가 잘못되었습니다. 수정: Limit Changer가 메모리에서 이 번호를 고칩니다(IMT 파일은 변경하지 않음). 전체 모드에서는 이미 그렇게 했습니다.\n• 전체 모드 + Light and Shade: 차량이 더 이상 깜박이지 않습니다. 원인: Light and Shade는 차량 조명 데이터를 65 536대용 표에 저장하는데, 전체 모드에서는 차량 번호가 262 144까지 올라가 오류가 나고 게임이 그 프레임의 차량 그리기를 중단했습니다. 수정: Limit Changer가 메모리에서 이 표를 차량 한도에 맞춥니다 (Light and Shade 파일은 변경 없음)." },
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
