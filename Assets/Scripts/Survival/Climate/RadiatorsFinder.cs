using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;

namespace Survival {
    // Батареи дома из плана его отопления
    public static class RadiatorsFinder {
        private const int Reach = 2;

        public static IEnumerable<Radiator> Find(PlacedHouse house, DistrictUtilities utilities) {
            foreach ((HousePlan plan, int storey) in house.Plan.AllStoreys.Select((p, i) => (p, i))) {
                HouseNetwork heating = plan.Networks.Find(n => n.Kind == NetworkKind.Heat);
                if (heating == null) {
                    continue;
                }

                Vector2Int shift = house.Position + Vector2Int.up * (storey * Storeys.MapOffset);
                foreach (HouseNode node in heating.Nodes.Where(n => n.Type == HouseNodeType.Radiator)) {
                    yield return new Radiator { Cell = node.Position + shift, Supply = GetSupply(house, utilities), Valve = node.Item == null ? null : GetValve(node.Item, house, plan, shift, utilities) };
                }
            }
        }

        // Один вентиль и для расчёта, и для панели, которая висит на рисунке батареи
        public static RadiatorValve GetValve(WallItemPlan item, PlacedHouse house, HousePlan plan, Vector2Int shift, DistrictUtilities utilities) {
            if (!utilities.RadiatorValves.TryGetValue(item, out RadiatorValve valve)) {
                List<Vector2Int> standing = new RectInt(item.Position + Vector2Int.down * Reach, new Vector2Int(WindowPlan.Width, Reach)).GetCells().Where(c => plan.GetRoom(c) != null).OrderByDescending(c => c.y).Select(c => c + shift).ToList();
                utilities.RadiatorValves[item] = valve = new RadiatorValve(item.Position + shift, standing, GetSupply(house, utilities));
            }

            return valve;
        }

        // Частный дом топит газовый котёл
        private static IReadOnlyReactiveProperty<bool> GetSupply(PlacedHouse house, DistrictUtilities utilities) => utilities.Watch(house, house.Plan.IsPrivate ? NetworkKind.Gas : NetworkKind.Heat);
    }
}
