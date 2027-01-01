using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где начинается партия: растения на траве у входа в стартовый дом, роботы в его прохладном подъезде.
    // Считается по плану, до построения карты проходимости
    public class StartPlaces {
        private const int SearchSize = 2500, DistanceFromDoor = 5, Spacing = 2, EdgeWidth = 4;

        private static readonly Vector2Int[] Sides = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };

        // Прохладнее всего там, где не живут. Гостиная — если больше негде
        private static readonly RoomType[] CoolRooms = { RoomType.Stairwell, RoomType.Hall, RoomType.Porch, RoomType.Workshop, RoomType.Kitchen, RoomType.LivingRoom };

        public List<Vector2Int> Plants { get; }
        public List<Vector2Int> Robots { get; }

        // Где гость ждёт у входа
        public List<Vector2Int> Porch { get; }

        // Улицы у края клетки: оттуда приходят и туда уходят
        public List<Vector2Int> Edge { get; }

        public StartPlaces(DistrictPlan plan, int plants, int robots) {
            PlacedHouse house = plan.StartHouse;
            List<Vector2Int> yard = WalkFrom(plan, GetPorch(house));
            Vector2Int door = yard[0];
            Plants = PickApart(yard.Where(c => IsLawn(plan, c) && (c - door).magnitude >= DistanceFromDoor), plants);
            if (Plants.Count < plants) {
                Plants = PickApart(yard, plants);
            }

            Porch = yard.Where(c => (c - door).magnitude is >= 2f and <= DistanceFromDoor).ToList();
            RectInt inner = new(plan.Area.min + Vector2Int.one * EdgeWidth, plan.Area.size - Vector2Int.one * (2 * EdgeWidth));
            Edge = plan.RoadCells.Where(c => plan.IsWalkable(c) && !inner.Contains(c)).ToList();
            Robots = PickRobots(house, robots);
        }

        public static Vector2 GetCenter(IReadOnlyCollection<Vector2Int> cells) => cells.Aggregate(Vector2.zero, (sum, c) => sum + c) / cells.Count;

        // Первая клетка улицы за входной дверью
        private static Vector2Int GetPorch(PlacedHouse house) {
            foreach (PassagePlan entrance in house.Plan.Passages.Where(p => p.IsEntrance)) {
                foreach (Vector2Int cell in entrance.Area.GetCells()) {
                    foreach (Vector2Int side in Sides) {
                        if (!house.Plan.IsInside(cell + side)) {
                            return cell + side + house.Position;
                        }
                    }
                }
            }

            return new Vector2Int(house.Area.xMin + house.Area.width / 2, house.Area.yMin - 1);
        }

        private static List<Vector2Int> WalkFrom(DistrictPlan plan, Vector2Int start) {
            List<Vector2Int> walked = new() { start };
            HashSet<Vector2Int> seen = new(walked);
            for (int i = 0; i < walked.Count && walked.Count < SearchSize; i++) {
                foreach (Vector2Int side in Sides) {
                    Vector2Int next = walked[i] + side;
                    if (plan.IsWalkable(next) && seen.Add(next)) {
                        walked.Add(next);
                    }
                }
            }

            return walked;
        }

        // Голая земля вокруг, и дом её не заслоняет: стены и крыша нарисованы поверх клеток за ним
        private static bool IsLawn(DistrictPlan plan, Vector2Int cell) {
            for (int x = -1; x <= 1; x++) {
                for (int y = -1; y <= 1; y++) {
                    if (!plan.IsFree(cell + new Vector2Int(x, y))) {
                        return false;
                    }
                }
            }

            return plan.Houses.All(h => cell.x < h.Area.xMin - 1 || cell.x > h.Area.xMax || cell.y < h.Area.yMin || cell.y > h.Area.yMax + PlacedHouse.RoofHeight);
        }

        private static List<Vector2Int> PickApart(IEnumerable<Vector2Int> cells, int count) {
            List<Vector2Int> picked = new();
            foreach (Vector2Int cell in cells) {
                if (picked.All(p => (p - cell).sqrMagnitude >= Spacing * Spacing)) {
                    picked.Add(cell);
                    if (picked.Count == count) {
                        break;
                    }
                }
            }

            return picked;
        }

        private static List<Vector2Int> PickRobots(PlacedHouse house, int count) {
            HashSet<Vector2Int> taken = house.Plan.Furniture.SelectMany(f => f.Footprint.GetCells()).Concat(house.Plan.AllStairs.SelectMany(s => s.Area.GetCells())).ToHashSet();
            List<Vector2Int> best = new();
            foreach (RoomPlan room in CoolRooms.SelectMany(type => house.Plan.Rooms.Where(r => r.Type == type))) {
                Vector2 center = room.Bounds.center;
                List<Vector2Int> free = room.Cells.Where(c => !taken.Contains(c)).OrderBy(c => (c - center).sqrMagnitude).ToList();
                List<Vector2Int> picked = PickApart(free, count);
                if (picked.Count > best.Count) {
                    best = picked;
                }

                if (best.Count == count) {
                    break;
                }
            }

            return best.Select(c => c + house.Position).ToList();
        }
    }
}
