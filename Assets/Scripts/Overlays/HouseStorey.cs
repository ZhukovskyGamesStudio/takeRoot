using System;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Один этаж дома, поставленного на карту: что спрятано в его стенах, показывают линзы. У каждой квартиры этажа своя запись
public abstract class HouseStorey {
    public HousePlan House;

    // Номер квартиры, 0 — отдельный дом или общие места
    public int Flat;

    // Где на карте начало этого этажа
    public Vector2Int Position;
    public RectInt Area;
}

public class HousePipes : HouseStorey {
    public HouseWater Water;
    public PlumbingPlan Plan;

    // Рисует ещё и трубы под полом, они на весь дом одни
    public bool HasUnder;
}

// Отопление, стоки, газ или связь
public class HouseNetworkStorey : HouseStorey {
    public HouseNetwork Plan;
    public IReadOnlyReactiveProperty<bool> IsLive;

    // Перекрыто ли на вводе в дом
    public Func<bool> IsClosed;
}
