using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Проводка одного хозяина на одном этаже дома, поставленного на карту
public class HouseWires : HouseStorey {
    // У частного дома щиток на все этажи один
    public HousePower Power;

    // Вводной щит всего дома
    public HousePower Main;
    public WiringPlan Plan;
    public override IEnumerable<Vector2Int> Cells => Plan.Wires.Keys;
    public override WireSides GetSides(Vector2Int cell) => Plan.Wires.GetValueOrDefault(cell);

    // Рисует ещё и кабели под полом, они на весь дом одни
    public bool HasUnder;

    // Провод приходит от столба, а не из-под земли
    public bool IsFromPole;
}
