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

    // Середина своих комнат: по ней видно, кто из соседей с какой стороны стены
    public Vector2 Middle {
        get {
            List<Vector2Int> cells = House.Rooms.Where(r => r.Flat == Flat).SelectMany(r => r.Cells).ToList();
            return cells.Count == 0 ? House.Size / 2 : new Vector2((float)cells.Average(c => c.x), (float)cells.Average(c => c.y));
        }
    }

    // Клетки, по которым идут линии этого хозяина
    public abstract IEnumerable<Vector2Int> Cells { get; }

    // Куда в этой клетке идёт линия
    public abstract WireSides GetSides(Vector2Int cell);
}

public class HousePipes : HouseStorey {
    public HouseWater Water;
    public PlumbingPlan Plan;
    public override IEnumerable<Vector2Int> Cells => Plan.Cold.Keys.Union(Plan.Hot.Keys);
    public override WireSides GetSides(Vector2Int cell) => Plan.Cold.GetValueOrDefault(cell) | Plan.Hot.GetValueOrDefault(cell);

    // Рисует ещё и трубы под полом, они на весь дом одни
    public bool HasUnder;
}

// Отопление, стоки, газ или связь
public class HouseNetworkStorey : HouseStorey {
    public HouseNetwork Plan;
    public IReadOnlyReactiveProperty<bool> IsLive;

    // Только у связи: роутеру нужен ещё и ток своей квартиры
    public IReadOnlyReactiveProperty<bool> IsRouterLive;

    // Перекрыто ли на вводе в дом
    public Func<bool> IsClosed;
    public override IEnumerable<Vector2Int> Cells => Plan.Lines.Keys;
    public override WireSides GetSides(Vector2Int cell) => Plan.Lines.GetValueOrDefault(cell);
}
