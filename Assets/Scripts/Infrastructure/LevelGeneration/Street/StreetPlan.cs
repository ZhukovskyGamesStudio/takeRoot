using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План улицы: дорога слева направо, вдоль неё тротуары и дома окнами друг к другу
    public class StreetPlan {
        public RectInt Area, Road;
        public readonly List<RectInt> Sidewalks = new();
        public readonly List<RectInt> Crossings = new();
        public readonly List<FencePlan> Fences = new();
        public readonly List<PlacedHouse> Houses = new();
        public readonly List<FurniturePlan> Objects = new();
        public PlacedHouse StartHouse;

        public bool IsBuilt(Vector2Int cell) {
            return Road.Contains(cell) || Sidewalks.Any(s => s.Contains(cell)) ||
                   Fences.Any(f => f.Area.Contains(cell)) || Houses.Any(h => h.Plan.IsInside(cell - h.Position));
        }
    }

    // Прямой кусок забора вдоль улицы. Цвет — как в стиле дома, которому он принадлежит.
    public class FencePlan {
        public RectInt Area;
        public PlacedHouse Owner;
    }

    // Чем живут хозяева: из этого следует всё, что стоит во дворе
    public enum YardCharacter {
        Flowers,
        Gardener,
        Family,
        Neglected
    }

    public class PlacedHouse {
        public HousePlan Plan;
        public Vector2Int Position;
        public bool IsStreetOnNorth;

        // Нечётная сторона улицы и чётная
        public int Number;

        // Какой по счёту стиль из конфига, по кругу
        public int StyleNumber;

        public YardCharacter Yard;

        // На сколько клеток дом стоит дальше от улицы, чем ближайшие к ней
        public int Setback;

        // Козырёк на столбах есть не у всех
        public bool HasCanopy;

        public RectInt Area => new(Position, Plan.Size);

        // На сколько клеток крыша двухэтажного дома нарисована выше обычной
        public int Lift => Plan.Upper == null ? 0 : Storeys.Height;
    }
}
