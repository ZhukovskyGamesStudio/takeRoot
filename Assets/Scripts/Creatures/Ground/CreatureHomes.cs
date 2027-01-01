using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где крупный зверь устраивает логово: магазин, иначе другой дом, где никто не жил
    public class CreatureHomes {
        private const int RoomyEnough = 24, Porch = 2;
        private const float StartDistance = 25f;

        private readonly DistrictPlan _plan;
        private readonly IRoomService _rooms;
        private readonly GiantMap _map;

        public CreatureHomes(DistrictPlan plan, IRoomService rooms, GiantMap map) {
            _plan = plan;
            _rooms = rooms;
            _map = map;
        }

        // null, если селиться негде
        public Room Pick(ICollection<PlacedHouse> taken) {
            PlacedHouse house = _plan?.Houses.Where(h => h != _plan.StartHouse && GetRank(h) > 0 && !taken.Contains(h))
                .OrderByDescending(GetRank).ThenByDescending(h => GetStartDistance(h) >= StartDistance).ThenBy(GetStartDistance).FirstOrDefault();
            return house == null ? null : _rooms.Rooms.Where(r => r.House == house && r.Storey == 0).OrderByDescending(r => r.Type == RoomType.Shop).ThenByDescending(r => r.Cells.Count).First();
        }

        private float GetStartDistance(PlacedHouse house) => _plan.StartHouse == null ? 0f : Vector2.Distance(house.Area.center, _plan.StartHouse.Area.center);

        private static int GetRank(PlacedHouse house) {
            bool isRoomy = house.Plan.Rooms.Any(r => r.Cells.Count >= RoomyEnough);
            return house.Plan.Scheme switch {
                HouseScheme.Shop => 5,
                HouseScheme.Supermarket => 4,
                HouseScheme.Garages when isRoomy => 3,
                HouseScheme.HeatPoint or HouseScheme.Kindergarten or HouseScheme.School => 2,
                HouseScheme.Sheds => 1,
                _ => 0
            };
        }

        public static HashSet<Vector2Int> GetEntrances(PlacedHouse house) {
            return house.Plan.Passages.Where(p => p.IsEntrance).SelectMany(p => p.Area.GetCells()).Select(c => c + house.Position).ToHashSet();
        }

        // Дом вместе с порогом: рядом с логовом не ходят и не прячутся
        public IEnumerable<Vector2Int> GetSurroundings(PlacedHouse house) {
            return new RectInt(house.Area.position + Vector2Int.down * Porch, house.Area.size + Vector2Int.up * Porch).GetCells();
        }

        // Самое просторное место комнаты
        public Vector2Int FindBed(Room room) {
            return room.Cells.Where(_map.IsFree).OrderByDescending(c => GetFreeSpace(room, c)).ThenBy(c => (c - (Vector2)room.House.Area.center).sqrMagnitude).DefaultIfEmpty(room.Cells.First()).First();
        }

        private int GetFreeSpace(Room room, Vector2Int cell) {
            // Прилавок в трёх клетках ближе к камере ещё закрывал бы спящего
            const int half = 3, below = 4, above = 1;
            int free = 0;
            for (int x = -half; x <= half; x++) {
                for (int y = -below; y <= above; y++) {
                    Vector2Int near = cell + new Vector2Int(x, y);
                    free += room.Cells.Contains(near) && _map.IsFree(near) ? 1 : 0;
                }
            }

            return free;
        }
    }
}
