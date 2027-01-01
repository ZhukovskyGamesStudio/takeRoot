using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Построенный в сцене район: по нему рисуются линзы и ложится снег
public interface IBuiltDistrict {
    DistrictPlan Plan { get; }
    DistrictUtilities Utilities { get; }

    // null, если своей проводки в доме нет
    HouseElectricity GetPower(PlacedHouse house);

    Transform Root { get; }
    Material TileMaterial { get; }
    List<Renderer> Grass { get; }

    List<HouseWires> Wires { get; }
    List<HousePipes> Pipes { get; }
    List<HouseNetworkStorey> Networks { get; }
    IReadOnlyList<StreetLine> PowerLines { get; }
    IReadOnlyList<StreetLine> WaterLines { get; }
}
