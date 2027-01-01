using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где поселился медведь: магазин, иначе другой дом, где никто не жил
    public class DenPicker {
        private const int RoomyEnough = 24;
        private const float StartDistance = 25f;

        private readonly DistrictPlan _plan;
        private readonly IRoomService _rooms;

        public DenPicker(DistrictPlan plan, IRoomService rooms) {
            _plan = plan;
            _rooms = rooms;
        }

        public Room Pick() {
            PlacedHouse house = _plan.Houses.Where(h => h != _plan.StartHouse && GetRank(h) > 0)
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
    }
}
