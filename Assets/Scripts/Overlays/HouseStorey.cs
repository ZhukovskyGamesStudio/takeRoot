using LevelGeneration;
using UnityEngine;

// Один этаж дома, поставленного на карту: что спрятано в его стенах, показывают линзы
public abstract class HouseStorey {
    public HousePlan House;

    // Где на карте начало этого этажа
    public Vector2Int Position;
    public RectInt Area;
}

public class HousePipes : HouseStorey {
    public PlumbingPlan Plan => House.Plumbing;
}
