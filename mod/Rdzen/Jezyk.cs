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
            ["uwaga_ht"] = new[] {
                "Full mode is not available with HundredTiles (it requires unchanged game code) – limits as in light mode.",
                "Pełny tryb niedostępny przy HundredTiles (wymaga niezmienionego kodu gry) – limity jak w trybie lekkim.",
                "Voller Modus mit HundredTiles nicht verfügbar (benötigt unveränderten Spielcode) – Limits wie im leichten Modus.",
                "Mode complet indisponible avec HundredTiles (il exige le code du jeu inchangé) – limites comme en mode léger.",
                "Modo completo no disponible con HundredTiles (requiere el código del juego sin cambios) – límites como en modo ligero.",
                "Полный режим недоступен с HundredTiles (ему нужен неизменённый код игры) – лимиты как в лёгком режиме.",
                "Modo completo indisponível com HundredTiles (exige o código do jogo inalterado) – limites como no modo leve.",
                "启用 HundredTiles 时无法使用完整模式（它需要未修改的游戏代码）—— 上限与轻量模式相同。",
                "HundredTiles 사용 시 전체 모드를 쓸 수 없습니다(게임 코드가 변경되지 않아야 함) – 한도는 라이트 모드와 같습니다." },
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
                "• Full mode + Adaptive Networks: its road data is now read from saves made with mixed old sizes (e.g. 36,864 segments and 65,536 nodes), instead of \"could not recognise the data size\" and lost Adaptive Networks settings. Cause: Limit Changer only knew saves where segments and nodes had the same old size. Now it tries every known combination and accepts one only when the saved lane list checks out.\n• Full mode + Intersection Marking Tool: copy/paste of markings and \"Apply to whole street\" work again, and saved lines are kept when a city loads (GitHub #10, rhmgerards). Cause: IMT stores the entrance number in 16 bits of a point ID; after IDs were widened to 32-bit this cut was lost, so no entrance was found.\n• Full mode + Adaptive Networks: saves in sizes not on the known list are now recognised from the data itself (GitHub #10).\n• Calm City Simulation: no more \"Array index is out of range\" when resuming the game (also in basic mode; Discord, Shanghai kid). Cause: its citizen cooldown tables have the game's old size (1,048,576), Limit Changer allows more citizens. They are now enlarged to the citizen limit.\n• Full mode + Commuter Destination: the mod loads again, which also fixes missing UnifiedUI buttons (Picker, Pedestrian Bridge…; Discord, war4sure). Cause: its interface DLL without game references was not adapted together with the DLL that implements it.",
                "• Pełny tryb + Adaptive Networks: jego dane dróg są teraz odczytywane z zapisów w mieszanych starych rozmiarach (np. 36 864 odcinków i 65 536 węzłów), zamiast „nie rozpoznano rozmiaru danych” i utraty ustawień Adaptive Networks. Przyczyna: Limit Changer znał tylko zapisy, w których odcinki i węzły miały ten sam stary rozmiar. Teraz sprawdza każde znane połączenie i przyjmuje je tylko wtedy, gdy zapisana lista pasów się zgadza.\n• Pełny tryb + Intersection Marking Tool: kopiowanie/wklejanie oznaczeń i „Zastosuj do całej ulicy” znów działają, a zapisane linie nie znikają przy wczytaniu miasta (GitHub #10, rhmgerards). Przyczyna: IMT trzyma numer wejścia w 16 bitach numeru punktu; po poszerzeniu numerów do 32 bitów to obcięcie znikało i wejście nie było znajdowane.\n• Pełny tryb + Adaptive Networks: zapisy w rozmiarach spoza znanej listy są teraz rozpoznawane z samych danych (GitHub #10).\n• Calm City Simulation: koniec z „Array index is out of range” przy wznawianiu gry (także w trybie podstawowym; Discord, Shanghai kid). Przyczyna: jego tablice odnowienia mieszkańców mają stary rozmiar gry (1 048 576), a Limit Changer pozwala na więcej mieszkańców. Teraz są powiększane do limitu mieszkańców.\n• Pełny tryb + Commuter Destination: mod znowu się wczytuje, co naprawia też brakujące przyciski UnifiedUI (Picker, Pedestrian Bridge…; Discord, war4sure). Przyczyna: jego DLL z interfejsem, bez odwołań do gry, nie był przerabiany razem z DLL, który ten interfejs implementuje.",
                "• Vollmodus + Adaptive Networks: seine Straßendaten werden jetzt auch aus Spielständen mit gemischten alten Größen gelesen (z. B. 36.864 Segmente und 65.536 Knoten), statt „Datengröße nicht erkannt“ und verlorener Adaptive-Networks-Einstellungen. Ursache: Limit Changer kannte nur Spielstände, in denen Segmente und Knoten dieselbe alte Größe hatten. Jetzt prüft er jede bekannte Kombination und übernimmt sie nur, wenn die gespeicherte Spurliste stimmt.\n• Vollmodus + Intersection Marking Tool: Kopieren/Einfügen von Markierungen und „Auf ganze Straße anwenden“ funktionieren wieder, gespeicherte Linien bleiben beim Laden erhalten (GitHub #10, rhmgerards). Ursache: IMT speichert die Einfahrtsnummer in 16 Bit einer Punkt-ID; nach der Umstellung auf 32-Bit-IDs fiel diese Kürzung weg, sodass keine Einfahrt gefunden wurde.\n• Vollmodus + Adaptive Networks: Spielstände mit Größen außerhalb der bekannten Liste werden jetzt anhand der Daten selbst erkannt (GitHub #10).\n• Calm City Simulation: kein „Array index is out of range“ mehr beim Fortsetzen (auch im Basismodus; Discord, Shanghai kid). Ursache: seine Bürger-Abklingtabellen haben die alte Spielgröße (1.048.576), Limit Changer erlaubt mehr Bürger. Sie werden jetzt auf das Bürgerlimit vergrößert.\n• Vollmodus + Commuter Destination: der Mod lädt wieder, dadurch fehlen auch keine UnifiedUI-Schaltflächen mehr (Picker, Pedestrian Bridge…; Discord, war4sure). Ursache: seine Schnittstellen-DLL ohne Spielbezug wurde nicht zusammen mit der implementierenden DLL angepasst.",
                "• Mode complet + Adaptive Networks : ses données de routes sont maintenant lues depuis les sauvegardes aux anciennes tailles mélangées (ex. 36 864 segments et 65 536 nœuds), au lieu de « taille des données non reconnue » et de réglages Adaptive Networks perdus. Cause : Limit Changer ne connaissait que les sauvegardes où segments et nœuds avaient la même ancienne taille. Il essaie maintenant chaque combinaison connue et n'en accepte une que si la liste des voies enregistrée est cohérente.\n• Mode complet + Intersection Marking Tool : copier/coller des marquages et « Appliquer à toute la rue » fonctionnent à nouveau, et les lignes enregistrées sont conservées au chargement (GitHub #10, rhmgerards). Cause : IMT stocke le numéro d'entrée sur 16 bits d'un identifiant de point ; après le passage des ID en 32 bits, cette coupe avait disparu et aucune entrée n'était trouvée.\n• Mode complet + Adaptive Networks : les sauvegardes dans des tailles hors de la liste connue sont maintenant reconnues à partir des données elles-mêmes (GitHub #10).\n• Calm City Simulation : plus de « Array index is out of range » à la reprise du jeu (aussi en mode de base ; Discord, Shanghai kid). Cause : ses tables de délai des citoyens ont l'ancienne taille du jeu (1 048 576), Limit Changer autorise plus de citoyens. Elles sont maintenant agrandies à la limite des citoyens.\n• Mode complet + Commuter Destination : le mod se charge à nouveau, ce qui corrige aussi les boutons UnifiedUI manquants (Picker, Pedestrian Bridge… ; Discord, war4sure). Cause : sa DLL d'interface sans référence au jeu n'était pas adaptée avec la DLL qui l'implémente.",
                "• Modo completo + Adaptive Networks: sus datos de carreteras ahora se leen de partidas guardadas con tamaños antiguos mezclados (p. ej. 36.864 segmentos y 65.536 nodos), en lugar de «tamaño de datos no reconocido» y ajustes de Adaptive Networks perdidos. Causa: Limit Changer solo conocía partidas en las que segmentos y nodos tenían el mismo tamaño antiguo. Ahora prueba cada combinación conocida y solo acepta una si la lista de carriles guardada cuadra.\n• Modo completo + Intersection Marking Tool: copiar/pegar marcas y «Aplicar a toda la calle» vuelven a funcionar, y las líneas guardadas se conservan al cargar (GitHub #10, rhmgerards). Causa: IMT guarda el número de entrada en 16 bits del ID de punto; al ampliar los ID a 32 bits se perdía ese recorte y no se encontraba la entrada.\n• Modo completo + Adaptive Networks: las partidas con tamaños fuera de la lista conocida ahora se reconocen a partir de los propios datos (GitHub #10).\n• Calm City Simulation: ya no aparece «Array index is out of range» al reanudar (también en modo básico; Discord, Shanghai kid). Causa: sus tablas de espera de ciudadanos tienen el tamaño antiguo del juego (1.048.576) y Limit Changer permite más ciudadanos. Ahora se amplían al límite de ciudadanos.\n• Modo completo + Commuter Destination: el mod vuelve a cargarse, lo que también arregla los botones de UnifiedUI que faltaban (Picker, Pedestrian Bridge…; Discord, war4sure). Causa: su DLL de interfaz sin referencias al juego no se adaptaba junto con la DLL que la implementa.",
                "• Полный режим + Adaptive Networks: его данные дорог теперь читаются из сохранений со смешанными старыми размерами (например, 36 864 сегмента и 65 536 узлов), вместо «размер данных не распознан» и потери настроек Adaptive Networks. Причина: Limit Changer знал только сохранения, где у сегментов и узлов был одинаковый старый размер. Теперь он проверяет каждое известное сочетание и принимает его, только если сохранённый список полос сходится.\n• Полный режим + Intersection Marking Tool: копирование/вставка разметки и «Применить ко всей улице» снова работают, а сохранённые линии не пропадают при загрузке (GitHub #10, rhmgerards). Причина: IMT хранит номер въезда в 16 битах номера точки; после расширения номеров до 32 бит это обрезание пропало, и въезд не находился.\n• Полный режим + Adaptive Networks: сохранения с размерами вне известного списка теперь распознаются по самим данным (GitHub #10).\n• Calm City Simulation: больше нет «Array index is out of range» при продолжении игры (и в базовом режиме; Discord, Shanghai kid). Причина: его таблицы задержек жителей имеют старый размер игры (1 048 576), а Limit Changer допускает больше жителей. Теперь они увеличиваются до лимита жителей.\n• Полный режим + Commuter Destination: мод снова загружается, что также возвращает пропавшие кнопки UnifiedUI (Picker, Pedestrian Bridge…; Discord, war4sure). Причина: его DLL с интерфейсом без ссылок на игру не адаптировалась вместе с DLL, которая его реализует.",
                "• Modo completo + Adaptive Networks: os dados de estradas agora são lidos de saves com tamanhos antigos misturados (ex. 36.864 segmentos e 65.536 nós), em vez de «tamanho dos dados não reconhecido» e configurações do Adaptive Networks perdidas. Causa: o Limit Changer só conhecia saves em que segmentos e nós tinham o mesmo tamanho antigo. Agora testa cada combinação conhecida e só aceita uma quando a lista de faixas salva confere.\n• Modo completo + Intersection Marking Tool: copiar/colar marcações e «Aplicar à rua inteira» voltam a funcionar, e as linhas salvas são mantidas ao carregar (GitHub #10, rhmgerards). Causa: o IMT guarda o número da entrada em 16 bits do ID do ponto; com os IDs ampliados para 32 bits esse corte se perdia e a entrada não era encontrada.\n• Modo completo + Adaptive Networks: saves com tamanhos fora da lista conhecida agora são reconhecidos pelos próprios dados (GitHub #10).\n• Calm City Simulation: não aparece mais «Array index is out of range» ao retomar o jogo (também no modo básico; Discord, Shanghai kid). Causa: suas tabelas de espera dos cidadãos têm o tamanho antigo do jogo (1.048.576) e o Limit Changer permite mais cidadãos. Agora são ampliadas até o limite de cidadãos.\n• Modo completo + Commuter Destination: o mod volta a carregar, o que também corrige os botões do UnifiedUI que faltavam (Picker, Pedestrian Bridge…; Discord, war4sure). Causa: sua DLL de interface sem referências ao jogo não era adaptada junto com a DLL que a implementa.",
                "• 完整模式 + Adaptive Networks：现在可以读取混合旧尺寸存档中的道路数据（例如 36,864 个路段和 65,536 个节点），不再出现“无法识别数据大小”并丢失 Adaptive Networks 设置。原因：Limit Changer 只认识路段和节点旧尺寸相同的存档。现在会尝试所有已知组合，只有在存档中的车道列表核对无误时才采用。\n• 完整模式 + Intersection Marking Tool：标线的复制/粘贴和“应用到整条街道”恢复正常，载入城市时已保存的线条不再丢失（GitHub #10，rhmgerards）。原因：IMT 把入口编号存放在点 ID 的 16 位中；ID 扩展为 32 位后这一截断丢失，导致找不到入口。\n• 完整模式 + Adaptive Networks：不在已知列表中的存档尺寸现在会根据数据本身识别（GitHub #10）。\n• Calm City Simulation：继续游戏时不再出现“Array index is out of range”（基础模式也一样；Discord，Shanghai kid）。原因：它的市民冷却表使用游戏旧尺寸（1,048,576），而 Limit Changer 允许更多市民。现在会扩大到市民上限。\n• 完整模式 + Commuter Destination：该模组重新可以加载，同时修复了缺失的 UnifiedUI 按钮（Picker、Pedestrian Bridge 等；Discord，war4sure）。原因：它不引用游戏的接口 DLL 没有和实现该接口的 DLL 一起转换。",
                "• 전체 모드 + Adaptive Networks: 이제 오래된 크기가 섞인 저장 파일(예: 세그먼트 36,864개, 노드 65,536개)에서도 도로 데이터를 읽습니다. 이전에는 \"데이터 크기를 인식하지 못함\"이 뜨고 Adaptive Networks 설정이 사라졌습니다. 원인: Limit Changer는 세그먼트와 노드의 옛 크기가 같은 저장 파일만 알고 있었습니다. 이제 알려진 모든 조합을 시도하고, 저장된 차선 목록이 맞을 때만 사용합니다.\n• 전체 모드 + Intersection Marking Tool: 표시 복사/붙여넣기와 \"거리 전체에 적용\"이 다시 작동하고, 도시를 불러올 때 저장된 선이 유지됩니다(GitHub #10, rhmgerards). 원인: IMT는 입구 번호를 점 ID의 16비트에 저장하는데, ID를 32비트로 넓힌 뒤 이 잘라내기가 사라져 입구를 찾지 못했습니다.\n• 전체 모드 + Adaptive Networks: 알려진 목록에 없는 크기의 저장 파일도 이제 데이터 자체로 인식합니다(GitHub #10).\n• Calm City Simulation: 게임을 재개할 때 \"Array index is out of range\"가 더 이상 나오지 않습니다(기본 모드 포함; Discord, Shanghai kid). 원인: 시민 쿨다운 표가 게임의 옛 크기(1,048,576)인데 Limit Changer는 더 많은 시민을 허용합니다. 이제 시민 한도까지 늘립니다.\n• 전체 모드 + Commuter Destination: 모드가 다시 로드되어 사라졌던 UnifiedUI 버튼(Picker, Pedestrian Bridge 등)도 돌아옵니다(Discord, war4sure). 원인: 게임을 참조하지 않는 인터페이스 DLL이 그것을 구현하는 DLL과 함께 변환되지 않았습니다." },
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
