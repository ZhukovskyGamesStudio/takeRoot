using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Место канализационного стояка на крыше: над ним вытяжная труба, а над кухонным заодно и вентшахта
    public class RoofRiser {
        public Vector2Int Position { get; private set; }

        public bool IsKitchen { get; private set; }

        // Слева направо, чтобы у обоих игроков порядок был один
        public static List<RoofRiser> Find(PlacedHouse house, Roof roof) {
            HousePlan top = house.Plan.AllStoreys.Last();
            HouseNetwork sewer = top.Networks.Find(n => n.Kind == NetworkKind.Sewer);
            if (sewer == null) {
                return new List<RoofRiser>();
            }

            return sewer.Nodes.Where(n => n.Type == HouseNodeType.Riser).Select(n => n.Position).Distinct()
                .Where(p => roof.House.Contains(p + house.Position))
                .OrderBy(p => p.x).ThenBy(p => p.y)
                .Select(p => new RoofRiser { Position = Lift(p + house.Position, roof), IsKitchen = IsByKitchen(top, p) })
                .ToList();
        }

        // Крыша нарисована выше дома, и по краю у неё свес в клетку
        public static Vector2Int Lift(Vector2Int cell, Roof roof) => cell + Vector2Int.up * (roof.Cells.yMin + 1 - roof.House.yMin);

        private static bool IsByKitchen(HousePlan plan, Vector2Int riser) {
            List<RoomType> around = new RectInt(riser - Vector2Int.one, Vector2Int.one * 3).GetCells().Select(plan.GetRoom).Where(r => r != null).Select(r => r.Type).ToList();
            return around.Any(t => t is RoomType.Kitchen or RoomType.CanteenKitchen) && !around.Any(t => t is RoomType.Bathroom or RoomType.Toilet);
        }
    }
}
