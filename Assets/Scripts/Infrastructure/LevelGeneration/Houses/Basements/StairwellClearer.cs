using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // На первом этаже подъезда место ближнего марша раньше пустовало, и там стояли ящики и коляски. Теперь там спуск в подвал:
    // что загораживает его или проход к дверям, переезжает к стене, а не поместится — уходит. Остальное стоит где стояло
    public static class StairwellClearer {
        private static readonly Vector2Int[] Neighbours = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        // У самой ближней стены до ящиков не добраться
        private const int WallGap = 1, DoorDepth = 2;

        public static void Clear(HousePlan house) {
            foreach (RoomPlan room in house.StairsBelow.Select(s => house.GetRoom(s.Area.position)).Distinct().ToList()) {
                // Ящики нужны всем, поэтому им место первым
                List<FurniturePlan> items = house.Furniture.Where(f => room.Cells.Contains(f.Footprint.position)).OrderByDescending(f => f.Type == FurnitureType.MailboxesFloor).ToList();
                HashSet<Vector2Int> free = GetFree(house, room);
                List<Vector2Int> doors = GetDoors(house, room);
                foreach (FurniturePlan item in items) {
                    if (!Fits(free, doors, item.Footprint) && !TryMove(house, room, free, doors, item)) {
                        house.Furniture.Remove(item);
                        continue;
                    }

                    free.ExceptWith(item.Footprint.GetCells());
                }
            }
        }

        private static HashSet<Vector2Int> GetFree(HousePlan house, RoomPlan room) {
            HashSet<Vector2Int> free = new(room.Cells);
            foreach (StairsPlan flight in house.AllStairs) {
                free.ExceptWith(flight.Area.GetCells());
            }

            return free;
        }

        // Куда нужно попасть: клетки перед всеми проёмами комнаты и у обоих маршей
        private static List<Vector2Int> GetDoors(HousePlan house, RoomPlan room) {
            List<Vector2Int> doors = house.StairsBelow.Select(s => s.Top).Concat(house.Stairs.Select(s => s.Foot)).Where(room.Cells.Contains).ToList();
            foreach (PassagePlan passage in house.Passages) {
                RectInt area = passage.Area;
                Vector2Int depth = passage.IsInHorizontalWall ? new Vector2Int(0, DoorDepth) : new Vector2Int(DoorDepth, 0);
                area.min -= depth;
                area.max += depth;
                doors.AddRange(area.GetCells().Where(room.Cells.Contains));
            }

            doors.AddRange(house.LiftEntrances.SelectMany(l => l.GetCells()).Where(room.Cells.Contains));
            return doors;
        }

        private static bool Fits(HashSet<Vector2Int> free, List<Vector2Int> doors, RectInt place) {
            HashSet<Vector2Int> left = new(free);
            foreach (Vector2Int cell in place.GetCells()) {
                if (!left.Remove(cell)) {
                    return false;
                }
            }

            if (!doors.All(left.Contains)) {
                return false;
            }

            Queue<Vector2Int> queue = new();
            queue.Enqueue(doors[0]);
            left.Remove(doors[0]);
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int next in Neighbours.Select(n => cell + n).Where(left.Remove)) {
                    queue.Enqueue(next);
                }
            }

            return !doors.Any(left.Contains);
        }

        private static bool TryMove(HousePlan house, RoomPlan room, HashSet<Vector2Int> free, List<Vector2Int> doors, FurniturePlan item) {
            RectInt bounds = room.Bounds;
            Vector2Int from = item.Position;
            foreach (Vector2Int place in room.Cells.OrderBy(c => (c - from).sqrMagnitude).ThenBy(c => c.x).ThenBy(c => c.y)) {
                RectInt footprint = FurnitureShapes.Get(item.Type).GetFootprint(place);
                Side wall = footprint.yMax == bounds.yMax ? Side.North : footprint.xMin == bounds.xMin ? Side.West : footprint.xMax == bounds.xMax ? Side.East : Side.None;
                bool isTurned = item.Type == FurnitureType.ChairSide && wall != item.Wall;
                if (wall == Side.None || isTurned || footprint.yMin < bounds.yMin + WallGap || HidesFlight(house, item.Type, footprint) || !Fits(free, doors, footprint)) {
                    continue;
                }

                item.Position = place;
                item.Wall = wall;
                return true;
            }

            return false;
        }

        // Рисунок поднимается над местом и закрыл бы ступени
        private static bool HidesFlight(HousePlan house, FurnitureType type, RectInt footprint) {
            RectInt drawn = new(footprint.position, new Vector2Int(footprint.width, Mathf.RoundToInt(FurnitureShapes.Get(type).Height)));
            return house.AllStairs.Any(s => s.Area.Overlaps(drawn));
        }
    }
}