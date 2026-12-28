using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Проводка одного этажа дома, поставленного на карту
public class HouseWires {
    public WiringPlan Plan;

    // Где на карте начало этого этажа
    public Vector2Int Position;
    public RectInt Area;

    // Провод от столба к этому дому
    public readonly List<Renderer> Drop = new();
}
