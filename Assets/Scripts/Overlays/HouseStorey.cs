using System;
using System.Collections.Generic;
using System.Linq;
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

    // Дорожка в общей с соседями стене: -1, 0 или 1. Её выбирает линза, когда строит этаж
    public int Lane;

    // Клетки, по которым идут линии этого хозяина
    public abstract IEnumerable<Vector2Int> Cells { get; }
}

public class HousePipes : HouseStorey {
    public HouseWater Water;
    public PlumbingPlan Plan;
    public override IEnumerable<Vector2Int> Cells => Plan.Cold.Keys.Union(Plan.Hot.Keys);

    // Рисует ещё и трубы под полом, они на весь дом одни
    public bool HasUnder;
}

// Отопление, стоки, газ или связь
public class HouseNetworkStorey : HouseStorey {
    public HouseNetwork Plan;
    public IReadOnlyReactiveProperty<bool> IsLive;

    // Перекрыто ли на вводе в дом
    public Func<bool> IsClosed;
    public override IEnumerable<Vector2Int> Cells => Plan.Lines.Keys;
}
