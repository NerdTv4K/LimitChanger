using System.Collections.Generic;

// Konfiguracja przeróbki numerów WSZYSTKICH obiektów z kontenerów Array16<T>: postacie w ruchu, budynki, odcinki, węzły,
// bloki stref, pojazdy, pojazdy zaparkowane. Wszystkie numery są poszerzane, więc tworzą jedną klasę „ID”.
// Osobne korzenie odgradzają ushort, które NIE są numerami obiektów (prefaby, bufory, liczniki, impulsy, flagi).
public static class Obiekty
{
    public static readonly string[] Typy = { "CitizenInstance", "Building", "NetSegment", "NetNode", "ZoneBlock", "Vehicle", "VehicleParked", "PropInstance" };

    public static AnalizaId NowaAnaliza()
    {
        var a = new AnalizaId(Typy);
        foreach (var p in new[] {
                     // postacie
                     "Citizen::m_instance", "CitizenInstance::m_nextGridInstance", "CitizenInstance::m_nextSourceInstance", "CitizenInstance::m_nextTargetInstance",
                     "Building::m_sourceCitizens", "Building::m_targetCitizens", "NetNode::m_targetCitizens",
                     // budynki
                     "Building::m_nextGridBuilding", "Building::m_nextGridBuilding2", "Building::m_subBuilding", "Building::m_parentBuilding",
                     "Citizen::m_homeBuilding", "Citizen::m_workBuilding", "Citizen::m_visitBuilding", "Citizen::m_hotelBuilding",
                     "CitizenUnit::m_building", "CitizenInstance::m_sourceBuilding", "CitizenInstance::m_targetBuilding",
                     // sieci
                     "NetNode::m_nextGridNode", "NetNode::m_segment0", "NetNode::m_segment1", "NetNode::m_segment2", "NetNode::m_segment3",
                     "NetNode::m_segment4", "NetNode::m_segment5", "NetNode::m_segment6", "NetNode::m_segment7", "NetNode::m_building",
                     "NetSegment::m_nextGridSegment", "NetSegment::m_startNode", "NetSegment::m_endNode", "Building::m_netNode", "NetLane::m_segment",
                     // bloki stref
                     "NetSegment::m_blockStartLeft", "NetSegment::m_blockStartRight", "NetSegment::m_blockEndLeft", "NetSegment::m_blockEndRight",
                     // pojazdy
                     "Vehicle::m_nextGridVehicle", "Vehicle::m_nextOwnVehicle", "Vehicle::m_nextGuestVehicle", "Vehicle::m_leadingVehicle",
                     "Vehicle::m_trailingVehicle", "Vehicle::m_sourceBuilding", "Vehicle::m_targetBuilding", "Citizen::m_vehicle", "Citizen::m_parkedVehicle",
                     "Building::m_ownVehicles", "Building::m_guestVehicles", "VehicleParked::m_nextGridParked", "CitizenUnit::m_vehicle",
                     // propy
                     "PropInstance::m_nextGridProp" })
            a.Polacz("F:" + p, AnalizaId.Korzen);
        foreach (var g in new[] { "CitizenManager::m_citizenGrid", "BuildingManager::m_buildingGrid", "BuildingManager::m_buildingGrid2",
                     "NetManager::m_nodeGrid", "NetManager::m_segmentGrid", "ZoneManager::m_zoneGrid", "VehicleManager::m_vehicleGrid",
                     "VehicleManager::m_vehicleGrid2", "VehicleManager::m_parkedGrid", "PropManager::m_propGrid" })
            a.Polacz(AnalizaId.Element("F:" + g), AnalizaId.Korzen);
        // Listy numerów odcinków w narzędziu zaznaczania dróg – mody (TM:PE RoadSelectionUtil) czytają je przez refleksję
        // jako FastList<numer>; w grze muszą być poszerzone tak samo.
        foreach (var k in new[] { "NetAdjust::m_tempPath", "NetAdjust::m_startPath", "NetAdjust::m_endPath", "NetAdjust::m_segmentQueue" })
            a.Polacz(AnalizaId.ElementKolekcji("F:" + k, 0), AnalizaId.Korzen);

        Korzen(a, "PREFAB", "Building::m_infoIndex", "CitizenInstance::m_infoIndex", "Vehicle::m_infoIndex", "VehicleParked::m_infoIndex",
            "NetNode::m_infoIndex", "NetSegment::m_infoIndex", "TreeInstance::m_infoIndex", "PropInstance::m_infoIndex", "PropInstance::m_logoIndex");
        Korzen(a, "WIEK", "Citizen::m_age");
        Korzen(a, "BUFOR", "Building::m_electricityBuffer", "Building::m_waterBuffer", "Building::m_sewageBuffer", "Building::m_heatingBuffer",
            "Building::m_garbageBuffer", "Building::m_crimeBuffer", "Building::m_mailBuffer", "Building::m_customBuffer1", "Building::m_customBuffer2",
            "Building::m_buildWaterHeight", "Building::m_roomCost", "Building::m_roomCostTarget", "Building::m_roomMax", "Building::m_roomUsed",
            "Building::m_roomLeftToUse", "Building::m_roomBecomeVacant", "Building::m_roomBecomeUsed", "NetSegment::m_noiseBuffer",
            "NetNode::m_finalCounter", "NetNode::m_tempCounter", "CitizenUnit::m_goods", "Vehicle::m_transferSize", "PropInstance::m_posY");
        Korzen(a, "PULS", "ElectricityManager/Cell::m_pulseGroup", "ElectricityManager/PulseUnit::m_group", "ElectricityManager/PulseGroup::m_mergeIndex",
            "WaterManager/Cell::m_waterPulseGroup", "WaterManager/Node::m_waterPulseGroup", "WaterManager/PulseUnit::m_group",
            "WaterManager/Node::m_curWaterPressure", "ElectricityManager/Cell::m_extraCharge");
        Korzen(a, "FLAGI", "TreeInstance::m_flags", "PropInstance::m_flags", "VehicleParked::m_flags", "NetLane::m_flags", "PropInstance::m_angle");
        return a;
    }

    private static void Korzen(AnalizaId a, string nazwa, params string[] pola)
    {
        a.Korzenie.Add(nazwa);
        foreach (var p in pola) a.Polacz("F:" + p, nazwa);
    }

    // Nazwy parametrów ushort, które w grze (prawie) zawsze są numerem obiektu – po nich rozpoznajemy parametry łatek Harmony
    // w modach (Harmony wiąże je z oryginałem po nazwie). Liczone PRZED przeróbką gry.
    public static HashSet<string> NazwyParametrow(AnalizaId a, params Mono.Cecil.ModuleDefinition[] moduly)
    {
        var id = new Dictionary<string, int>(); var wszystkie = new Dictionary<string, int>();
        foreach (var mod in moduly)
            foreach (var t in AnalizaId.Wszystkie(mod.Types))
                foreach (var m in t.Methods)
                    for (int i = 0; i < m.Parameters.Count; i++)
                    {
                        var p = m.Parameters[i];
                        if (!AnalizaId.Ushort(p.ParameterType) || string.IsNullOrEmpty(p.Name)) continue;
                        wszystkie[p.Name] = (wszystkie.TryGetValue(p.Name, out var n) ? n : 0) + 1;
                        if (a.DoPoszerzenia(AnalizaId.Param(m, i))) id[p.Name] = (id.TryGetValue(p.Name, out var k) ? k : 0) + 1;
                    }
        var w = new HashSet<string>();
        foreach (var kv in id)
            if (kv.Value >= 2 && kv.Value >= 0.9 * wszystkie[kv.Key]) w.Add(kv.Key);
        return w;
    }

    // Nazwy metod gry zwracających ushort, który (prawie) zawsze jest numerem obiektu (TransportLine.GetNextStop…).
    // Łatka nazwana „<metoda>Prefix/Postfix” z parametrem ref ushort __result musi wtedy dostać typ poszerzonej gry.
    public static HashSet<string> NazwyZwrotow(AnalizaId a, params Mono.Cecil.ModuleDefinition[] moduly)
    {
        var id = new Dictionary<string, int>(); var wszystkie = new Dictionary<string, int>();
        foreach (var mod in moduly)
            foreach (var t in AnalizaId.Wszystkie(mod.Types))
                foreach (var m in t.Methods)
                {
                    if (!AnalizaId.Ushort(m.ReturnType)) continue;
                    wszystkie[m.Name] = (wszystkie.TryGetValue(m.Name, out var n) ? n : 0) + 1;
                    if (a.DoPoszerzenia(AnalizaId.Zwrot(m))) id[m.Name] = (id.TryGetValue(m.Name, out var k) ? k : 0) + 1;
                }
        var w = new HashSet<string>();
        foreach (var kv in id)
            if (kv.Value == wszystkie[kv.Key]) w.Add(kv.Key);
        return w;
    }

    // Gra + ICities (interfejsy i klasy bazowe dla modów: OnBuildingCreated(ushort), GetRandomBuilding, RoadJunctionHandler…).
    public static AnalizaId AnalizujGre(Mono.Cecil.ModuleDefinition gra, params Mono.Cecil.ModuleDefinition[] inne)
    {
        var a = NowaAnaliza();
        for (int r = 0; r < 2; r++)
        {
            foreach (var m in inne) a.Analizuj(m);
            a.Analizuj(gra);
        }
        return a;
    }
}
