using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План улицы: дорога слева направо, вдоль неё тротуары и дома окнами друг к другу
    public class StreetPlan {
        public RectInt Area, Road;
        public readonly List<RectInt> Sidewalks = new();
        public readonly List<RectInt> Crossings = new();
        public readonly List<PlacedHouse> Houses = new();
        public readonly List<FurniturePlan> Objects = new();
        public PlacedHouse StartHouse;

        public bool IsBuilt(Vector2Int cell) {
            return Road.Contains(cell) || Sidewalks.Any(s => s.Contains(cell)) || Houses.Any(h => h.Plan.IsInside(cell - h.Position));
        }
    }

    public class PlacedHouse {
        public HousePlan Plan;
        public Vector2Int Position;
        public bool IsStreetOnNorth;

        // Какой по счёту стиль из конфига, по кругу
        public int StyleNumber;

        public RectInt Area => new(Position, Plan.Size);
    }
}
