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
    }
}
