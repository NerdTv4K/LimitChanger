using System.Collections.Generic;
using Mono.Cecil.Cil;

// Konfiguracja przeróbki numeru postaci w ruchu (CitizenInstance): ushort → uint, limit 65 536 → Limit.
// Wspólna dla narzędzia (Typy.exe), testów i patchera PatchLoadera.
public static class Postacie
{
    public const int Limit = 262144; // postacie w ruchu (×4)
    public const string KluczZapisu = "User/Limity Bez Granic/Postacie 262144";

    // Nazwy parametrów numeru postaci w grze – po nich rozpoznajemy parametry łatek Harmony w modach.
    public static readonly HashSet<string> NazwyParametrow = new HashSet<string>
    { "instanceID", "instanceId", "instance", "citizenInstance", "citizenInstanceID", "citizenInstanceId", "ignoreInstance", "otherInstance", "otherID", "instanceIndex" };

    public static AnalizaId NowaAnaliza()
    {
        var a = new AnalizaId("CitizenInstance");
        foreach (var p in new[] { "Citizen::m_instance", "CitizenInstance::m_nextGridInstance", "CitizenInstance::m_nextSourceInstance",
                     "CitizenInstance::m_nextTargetInstance", "Building::m_sourceCitizens", "Building::m_targetCitizens", "NetNode::m_targetCitizens" })
            a.Polacz("F:" + p, AnalizaId.Korzen);
        a.Polacz(AnalizaId.Element("F:CitizenManager::m_citizenGrid"), AnalizaId.Korzen);
        Korzen(a, "BUDYNEK", "Building::m_nextGridBuilding", "Citizen::m_homeBuilding");
        Korzen(a, "POJAZD", "Vehicle::m_nextGridVehicle", "Citizen::m_vehicle");
        Korzen(a, "WEZEL", "NetNode::m_nextGridNode", "NetSegment::m_startNode");
        Korzen(a, "ODCINEK", "NetSegment::m_nextGridSegment", "NetNode::m_segment0");
        Korzen(a, "PREFAB", "CitizenInstance::m_infoIndex", "Building::m_infoIndex");
        Korzen(a, "WIEK", "Citizen::m_age");
        foreach (var p in new[] {
                     "F:CitizenInstance::m_targetBuilding", "F:CitizenInstance::m_sourceBuilding",
                     "P:*::SetSource(System.UInt16,CitizenInstance&,System.UInt16)#2", "P:*::SetTarget(System.UInt16,CitizenInstance&,System.UInt16)#2",
                     "P:*::SetTarget(System.UInt16,CitizenInstance&,System.UInt16,System.Boolean)#2",
                     "R:*::GetTargetID(System.UInt16,CitizenInstance&)",
                     "F:RacerData::m_racerID", "E:F:RaceEventWorldInfoPanel::m_RankingListRacerID" })
            a.Podwojne.Add(p);
        return a;
    }

    private static void Korzen(AnalizaId a, string nazwa, params string[] pola)
    {
        a.Korzenie.Add(nazwa);
        foreach (var p in pola) a.Polacz("F:" + p, nazwa);
    }

    // Stałe limitu w CitizenManager: tablica, bufor renderowania (bit na postać), porcje symulacji (16 klatek), pętla UpdateData.
    public static void Stale(PrzerabiaczId p)
    {
        p.ZamienStala("CitizenManager", "Awake", 65536, Limit, c => c == Code.Newobj);
        p.ZamienStala("CitizenManager", "Awake", 1024, Limit / 64, c => c == Code.Newarr);
        p.ZamienStala("CitizenManager", "SimulationStepImpl", 4096, Limit / 16, c => c == Code.Mul);
        p.ZamienStala("CitizenManager", "UpdateData", 65536, Limit);
        // Faza klatki postaci przy rysowaniu i wygładzaniu ruchu: (id << 4) / 65536 = numer porcji symulacji (0–15),
        // w której postać jest liczona. Po zmianie porcji na Limit / 16 symulacja liczy postać id w porcji id / 16 384,
        // a rysowanie zakładało id / 4 096 – interpolacja zaczynała się od nowa w złej klatce i pieszy „cofał się”.
        foreach (var m in new[] { "RenderInstance", "RenderOverlay", "GetSmoothPosition", "RayCast" })
            p.ZamienStala("CitizenInstance", m, 65536, Limit, c => c == Code.Div_Un);
        // Rowerzysta: klatka pojazdu liczona z numeru postaci, która nim jedzie.
        p.ZamienStala("Vehicle", "GetTargetFrame", 65536, Limit, c => c == Code.Div_Un);
    }

    // Pełna analiza gry (dwa przebiegi – klasy z pierwszego uzupełniają drugi).
    public static AnalizaId AnalizujGre(Mono.Cecil.ModuleDefinition gra)
    {
        var a = NowaAnaliza();
        a.Analizuj(gra);
        a.Analizuj(gra);
        return a;
    }

    // Klucze poszerzonych miejsc gry (przed przeróbką) – ziarna dla przeróbki modów.
    public static HashSet<string> Klucze(AnalizaId a)
    {
        var k = new HashSet<string>(a.SlotyId());
        k.UnionWith(a.PodwojneUzyte);
        k.Remove(AnalizaId.Korzen);
        return k;
    }
}
