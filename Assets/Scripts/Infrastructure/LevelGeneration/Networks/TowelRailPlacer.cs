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

        // Частный дом: каждый на лучшем месте, трубу от котла к нему подведут
        public void PlaceAll() {
            for (int storey = 0; storey < _network.Storeys.Count; storey++) {
                foreach (RoomPlan room in GetBathrooms(storey)) {
                    StoreyMap map = _network.Storeys[storey];
                    Vector2 target = GetTarget(map.Plan, room);
                    WallSpace space = new(map.Plan);
                    Hang(storey, room, map.GetWalls(room).OrderBy(w => IsFree(space, room, w) ? 0 : 1).ThenBy(w => (w - target).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First());
                }
            }
        }

        // Дом с центральным отоплением: в ванных друг над другом они висят прямо на общем стояке. Возвращает, где стояки
        public List<Vector2Int> PlaceOnRisers(ICollection<Vector2Int> taken) {
            List<(int storey, RoomPlan room)> left = Enumerable.Range(0, _network.Storeys.Count).SelectMany(s => GetBathrooms(s).Select(r => (s, r))).ToList();
            List<Vector2Int> risers = new();
            while (left.Count > 0) {
                RoomPlan lowest = left[0].room;
                List<(int storey, RoomPlan room)> column = left.GroupBy(r => r.storey).Select(g => g.FirstOrDefault(r => r.room == lowest || r.storey != left[0].storey && r.room.Bounds.Overlaps(lowest.Bounds))).Where(r => r.room != null).ToList();
                List<Vector2Int> places = FindRiser(column, taken.Concat(risers).ToList());
                if (places.Count == 0) {
                    // Этажи не совпали: у этой ванной свой стояк
                    column = column.Take(1).ToList();
                    places = FindRiser(column, risers);
                }

                left.RemoveAll(column.Contains);
                if (places.Count == 0) {
                    continue;
                }

                risers.Add(places[0]);
                _network.AddRiser(places[0], column.Max(r => r.storey));
                column.ForEach(r => Hang(r.storey, r.room, places[0]));
            }

            return risers;
        }

        // Стена на всех этажах до верхней ванной, не поперёк витрины внизу. Лучше там, где его видно и рядом горячая вода
        private List<Vector2Int> FindRiser(List<(int storey, RoomPlan room)> column, List<Vector2Int> taken) {
            const float window = 100f, hidden = 20f, nearOther = 5f;
            int top = column.Max(r => r.storey);
            List<(StoreyMap map, WallSpace space, RoomPlan room, Vector2 target)> rooms = column.Select(r => (_network.Storeys[r.storey], new WallSpace(_network.Storeys[r.storey].Plan), r.room, GetTarget(_network.Storeys[r.storey].Plan, r.room))).ToList();
            IEnumerable<Vector2Int> common = rooms[0].map.GetWalls(rooms[0].room);
            foreach (var other in rooms.Skip(1)) {
                common = common.Intersect(other.map.GetWalls(other.room));
            }

            return common.Where(w => _network.Storeys.Take(top + 1).All(s => s.IsWall(w)) && !taken.Contains(w)).OrderBy(GetScore).ThenBy(w => w.x).ThenBy(w => w.y).ToList();

            float GetScore(Vector2Int wall) {
                float score = taken.Any(t => (t - wall).sqrMagnitude <= 1) ? nearOther : 0f;
                score += _network.Storeys.Take(top + 1).Any(s => s.IsUnderWindow(wall)) ? window : 0f;
                foreach (var r in rooms) {
                    score += ((wall - r.target).magnitude + (IsFree(r.space, r.room, wall) ? 0f : hidden)) / rooms.Count;
                }

                return score;
            }
        }

        private IEnumerable<RoomPlan> GetBathrooms(int storey) => _network.Storeys[storey].Plan.Rooms.Where(r => r.Type == RoomType.Bathroom);

        private static bool IsFree(WallSpace space, RoomPlan room, Vector2Int wall) => room.Cells.Contains(wall + Vector2Int.down) && space.IsFree(room, WallItemType.TowelRail, wall, 0, 0.1f);

        private void Hang(int storey, RoomPlan room, Vector2Int wall) {
            HousePlan plan = _network.Storeys[storey].Plan;
            if (IsFree(new WallSpace(plan), room, wall)) {
                WallItemPlan item = new() { Type = WallItemType.TowelRail, Position = wall };
                plan.WallItems.Add(item);
                _network.AddItem(storey, HouseNodeType.TowelRail, item, room.Flat);
                return;
            }

            WallItemShape shape = WallItemShapes.Get(WallItemType.TowelRail);
            _network.AddNode(storey, HouseNodeType.TowelRail, wall, room.Flat, shape.Bottom + shape.Height / 2f);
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
