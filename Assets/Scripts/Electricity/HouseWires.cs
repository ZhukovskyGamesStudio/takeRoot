using LevelGeneration;
using UnityEngine;

// Проводка одного этажа дома, поставленного на карту
public class HouseWires {
    public HousePlan House;

    // Где на карте начало этого этажа
    public Vector2Int Position;
    public RectInt Area;

    // Щиток у всех этажей один
    public HousePower Power;

    public WiringPlan Plan => House.Wiring;

    // Провод приходит от столба, а не из-под земли
    public bool IsFromPole;
}
