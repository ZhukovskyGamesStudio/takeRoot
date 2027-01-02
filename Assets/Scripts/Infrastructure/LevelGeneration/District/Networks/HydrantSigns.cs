using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Табличка «ПГ» на ближнем к гидранту доме: по ней пожарные ищут люк
    public class HydrantSigns {
        private const float Reach = 20f * CityCells.TilesPerMeter;
        private readonly DistrictPlan _plan;

        public HydrantSigns(DistrictPlan plan) {
            _plan = plan;
        }

        public void HangAll() {
            Dictionary<PlacedHouse, List<Vector2Int>> places = _plan.Houses.Where(h => h.Plan.IsApartments || h.Plan.IsPublic || h.Plan.IsShop).ToDictionary(h => h, GetPlaces);
            foreach (NetworkNode hydrant in _plan.Networks.Nodes.Where(n => n.Type == NetworkNodeType.Hydrant)) {
                (PlacedHouse house, Vector2Int wall) = places.SelectMany(p => p.Value.Select(w => (house: p.Key, wall: w)))
                    .Where(p => GetDistance(p.house, p.wall, hydrant) <= Reach).OrderBy(p => GetDistance(p.house, p.wall, hydrant)).FirstOrDefault();
                if (house == null) {
                    continue;
                }

                house.Plan.WallItems.Add(new WallItemPlan { Type = WallItemType.HydrantSign, Position = wall });
                places[house] = GetPlaces(house);
            }
        }

        private static float GetDistance(PlacedHouse house, Vector2Int wall, NetworkNode hydrant) => Vector2.Distance(house.Position + wall, hydrant.Position);

        private static List<Vector2Int> GetPlaces(PlacedHouse house) {
            const float gap = 1f;
            HousePlan plan = house.Plan;
            WallSpace space = new(plan);
            return plan.Walls.Where(w => plan.Walls.Contains(w + Vector2Int.left) && plan.Walls.Contains(w + Vector2Int.right) && space.IsFreeOutside(WallItemType.HydrantSign, w, gap) && !IsAtSign(plan, w)).ToList();
        }

        // Номер дома, вывески, фриз магазина и козырьки в плане не записаны: они появляются у дверей при постройке
        private static bool IsAtSign(HousePlan plan, Vector2Int wall) {
            const int left = 6, right = 4, toNumber = 3, shopNumber = 2;
            if (plan.Passages.Any(p => p.IsEntrance && p.Outside == Side.South && wall.x >= p.Area.xMin - left && wall.x < p.Area.xMax + right) || plan.Rooms.Any(r => r.Type == RoomType.Shop && wall.x >= r.Bounds.xMin - 1 && wall.x <= r.Bounds.xMax)) {
                return true;
            }

            if (!plan.IsEndOn) {
                return false;
            }

            RectInt main = plan.GetBlocks()[0];
            return new[] { shopNumber, main.width / 2 }.Any(x => Mathf.Abs(wall.x - main.xMin - x) <= toNumber);
        }
    }
}
