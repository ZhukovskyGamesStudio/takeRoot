using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Слив: в какую стену уходит труба прибора. Без прибора — раковина персонала магазина, которую не рисуют
    public class DrainPoint {
        private const int MaxToWall = 3, MaxToOwnWall = 3;

        public int Storey;
        public RoomPlan Room;
        public Vector2Int Position;
        public FurniturePlan Device;

        // Унитаз тянет стояк к себе: толстую трубу далеко не ведут
        public float Weight => Device == null ? 0.1f : Device.Type == FurnitureType.Toilet ? 4f : 1f;

        // Стена, вдоль которой стоит ряд приборов
        public (Side, int) Wall => (Device.Wall, Device.Wall is Side.North or Side.South ? Position.y : Position.x);

        public static bool HasDrain(FurnitureType type) => type is FurnitureType.Toilet or FurnitureType.Sink or FurnitureType.Bath or FurnitureType.Shower or FurnitureType.Kitchen or FurnitureType.WashingMachine;

        // Стены с соседями лучше не трогать: с той стороны у них такой же санузел
        public static Vector2Int? FindOwnWall(StoreyMap map, FurniturePlan device) {
            if (FindWall(map, device) is not { } wall || map.GetRoom(device.Footprint.position) is not { Flat: > 0 } room || !map.IsShared(wall, room.Flat)) {
                return FindWall(map, device);
            }

            return map.GetWalls(room).Where(w => !map.IsShared(w, room.Flat) && Mathf.Abs(w.x - wall.x) + Mathf.Abs(w.y - wall.y) <= MaxToOwnWall)
                .OrderBy(w => (w - wall).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).DefaultIfEmpty(wall).First();
        }

        private static Vector2Int? FindWall(StoreyMap map, FurniturePlan device) {
            // Мойка стоит в третьей клетке столешницы, слив ванны со стороны смесителя
            const int kitchenSink = 2;
            RectInt place = device.Footprint;
            int shift = device.Type == FurnitureType.Kitchen ? kitchenSink : 0;
            Vector2Int cell = new(device.IsMirrored ? place.xMax - 1 - shift : place.xMin + shift, place.yMax - 1);
            Vector2Int back = device.IsMirrored ? Vector2Int.right : Vector2Int.left;
            (Vector2Int direction, int distance)[] ways = device.Type switch {
                FurnitureType.Toilet or FurnitureType.Sink => new[] { (back, MaxToWall) },
                FurnitureType.Bath => new[] { (back, 1), (device.Wall == Side.South ? Vector2Int.down : Vector2Int.up, MaxToWall) },
                _ => new[] { (Vector2Int.up, MaxToWall) }
            };
            foreach ((Vector2Int direction, int distance) in ways) {
                for (int i = 1; i <= distance; i++) {
                    if (map.IsWall(cell + direction * i)) {
                        return cell + direction * i;
                    }
                }
            }

            // За прибором проём или пусто: труба идёт вдоль пола к ближайшей стене комнаты
            RoomPlan room = map.GetRoom(place.position);
            return room == null ? null : map.GetWalls(room).OrderBy(w => (w - cell).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).Cast<Vector2Int?>().FirstOrDefault();
        }
    }
}
