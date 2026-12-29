using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Полотенцесушители ванных: на видимой стене, если там есть место, иначе только узел в стене у ванны
    public class TowelRailPlacer {
        private static readonly FurnitureType[] Wash = { FurnitureType.Bath, FurnitureType.Shower };

        private readonly HouseNetworkBuilder _network;

        public TowelRailPlacer(HouseNetworkBuilder network) {
            _network = network;
        }

        public void PlaceAll() {
            for (int storey = 0; storey < _network.Storeys.Count; storey++) {
                foreach (RoomPlan room in _network.Storeys[storey].Plan.Rooms.Where(r => r.Type == RoomType.Bathroom)) {
                    Place(storey, room);
                }
            }
        }

        private void Place(int storey, RoomPlan room) {
            StoreyMap map = _network.Storeys[storey];
            WallSpace space = new(map.Plan);
            Vector2 target = GetTarget(map.Plan, room);
            List<Vector2Int> walls = map.GetWalls(room).OrderBy(w => (w - target).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).ToList();
            foreach (Vector2Int wall in walls.Where(w => room.Cells.Contains(w + Vector2Int.down))) {
                if (space.IsFree(room, WallItemType.TowelRail, wall, 0, 0.1f)) {
                    WallItemPlan item = new() { Type = WallItemType.TowelRail, Position = wall };
                    map.Plan.WallItems.Add(item);
                    _network.AddItem(storey, HouseNodeType.TowelRail, item, room.Flat);
                    return;
                }
            }

            WallItemShape shape = WallItemShapes.Get(WallItemType.TowelRail);
            _network.AddNode(storey, HouseNodeType.TowelRail, walls[0], room.Flat, shape.Bottom + shape.Height / 2f);
        }

        // У стояка горячей воды, а где его нет — у ванны
        private static Vector2 GetTarget(HousePlan plan, RoomPlan room) {
            PipePoint riser = plan.Plumbing?.Points.Find(p => p.Type == PipePointType.Riser && p.HasHot && StoreyMap.Steps.Any(s => room.Cells.Contains(p.Position + s)));
            if (riser != null) {
                return riser.Position;
            }

            FurniturePlan bath = plan.Furniture.Find(f => Wash.Contains(f.Type) && room.Cells.Contains(f.Footprint.position));
            return bath != null ? bath.Footprint.center : room.Bounds.center;
        }
    }
}
