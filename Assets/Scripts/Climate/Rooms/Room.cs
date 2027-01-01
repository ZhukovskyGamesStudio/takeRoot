using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Помещение на карте. Всё, что не внутри домов, — одна общая комната «улица»
    public class Room {
        public int Id;

        // У улицы плана и дома нет
        public RoomPlan Plan;
        public PlacedHouse House;
        public int Storey;

        // Клетки карты, уже со сдвигом этажа. У улицы пусто
        public readonly HashSet<Vector2Int> Cells = new();

        public bool IsOutdoors => Plan == null;
        public RoomType? Type => Plan?.Type;

        // Та же квартира, а в частном доме тот же этаж. Общие места многоквартирного дома никому не свои
        public bool IsSameHome(Room other) {
            return House != null && House == other.House && Storey == other.Storey && Plan.Flat == other.Plan.Flat && (Plan.Flat != 0 || House.Plan.IsPrivate);
        }
    }
}
