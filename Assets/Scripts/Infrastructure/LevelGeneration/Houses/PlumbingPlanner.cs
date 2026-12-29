using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Водопровод отдельного дома: ввод из-под земли у кухни или ванной, водомер, настенный котёл и от него горячая вода.
    // Холодная и горячая идут рядом внутри стен над полом, под дверями — под полом, а к кранам поднимаются
    public class PlumbingPlanner {
        // Трубы доходят до низа котла и прячутся за ним
        private const int BoilerHeight = 3;

        // Под порогом труба лежит в полу, поэтому двери она лучше обойдёт
        private const float PassageCost = 5f;

        // Горячую ведут там, где уже лежит холодная
        private const float BesideColdCost = 0.6f;

        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private readonly HousePlan _plan;
        private readonly WallSpace _space;
        private readonly PlumbingPlan _plumbing = new();

        private IEnumerable<RoomPlan> WetRooms => _plan.Rooms.Where(r => r.Type is RoomType.Kitchen or RoomType.Bathroom or RoomType.Toilet);

        public PlumbingPlanner(HousePlan plan) {
            _plan = plan;
            _space = new WallSpace(plan);
        }

        // До шкафчиков и полок. На кухне подальше от плиты, а если там нет места, то в ванной или в прихожей
        public void HangBoiler() {
            List<FurniturePlan> stoves = _plan.Furniture.Where(f => f.Type == FurnitureType.KitchenStove).ToList();
            RoomType[] types = { RoomType.Kitchen, RoomType.Bathroom, RoomType.Pantry, RoomType.Hall };
            foreach (RoomPlan room in types.SelectMany(t => _plan.Rooms.Where(r => r.Type == t))) {
                List<Vector2Int> places = _space.GetVisibleWalls(room)
                    .Where(w => _space.IsFree(room, WallItemType.Boiler, w, 0, 0.1f) && !stoves.Any(s => w.x >= s.Footprint.xMin - 1 && w.x <= s.Footprint.xMax && room.Cells.Contains(s.Footprint.position)))
                    .ToList();
                if (places.Count > 0) {
                    // В углу он никому не мешает
                    Vector2Int place = places.OrderBy(p => Mathf.Min(p.x - room.Bounds.xMin, room.Bounds.xMax - 1 - p.x)).ThenByDescending(p => stoves.Count == 0 ? 0f : Mathf.Abs(p.x - stoves[0].Footprint.center.x)).ThenBy(p => p.x).ThenBy(p => p.y).First();
                    _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.Boiler, Position = place });
                    AddPoint(new PipePoint { Type = PipePointType.Boiler, Position = place, Height = BoilerHeight, HasHot = true });
                    return;
                }
            }
        }

        public void PlanTaps() {
            foreach (FurniturePlan device in _plan.Furniture) {
                if (Taps.Get(_plan, device) is { } tap) {
                    AddPoint(tap);
                }
            }
        }

        // Стояк там, где стены обоих этажей друг над другом. По боковой стене он слился бы на экране с трубой
        public static void AddRiser(HousePlan lower, HousePlan upper) {
            if (upper.Plumbing == null || lower.Plumbing == null) {
                return;
            }

            Vector2Int from = GetSource(lower).Position, to = upper.Plumbing.Points[0].Position;
            HashSet<Vector2Int> taken = lower.Plumbing.Points.Concat(upper.Plumbing.Points).Select(p => p.Position).ToHashSet();
            Vector2Int riser = lower.Walls.Where(w => upper.Walls.Contains(w) && !taken.Contains(w) && !lower.Windows.Any(i => i.Position.y == w.y && w.x >= i.Position.x && w.x < i.Position.x + WindowPlan.Width))
                .OrderBy(w => !Taps.IsInHorizontalWall(lower, w))
                .ThenBy(w => (w - from).magnitude + (w - to).magnitude + (IsBesideOther(taken, w) ? 4f : 0f)).ThenBy(w => w.x).ThenBy(w => w.y).First();
            lower.Plumbing.Points.Add(new PipePoint { Type = PipePointType.Riser, Position = riser, Height = WiringPlan.RunHeight, HasHot = true });
            upper.Plumbing.Points.Add(new PipePoint { Type = PipePointType.Riser, Position = riser, HasHot = true });
        }

        // Ввод с улицы в стене кухни или ванной, поближе к котлу
        public void PlaceMeter() {
            if (_plan.Plumbing == null) {
                return;
            }

            Vector2Int near = GetSource(_plan).Position;
            HashSet<Vector2Int> taken = _plumbing.Points.Select(p => p.Position).ToHashSet();
            HashSet<Vector2Int> wet = WetRooms.SelectMany(r => r.Cells).ToHashSet();
            Vector2Int place = _plan.Walls.Where(w => !taken.Contains(w) && Steps.Any(s => wet.Contains(w + s)))
                .OrderBy(w => (w - near).magnitude + (IsBesideOther(taken, w) ? 4f : 0f) + (Taps.IsInHorizontalWall(_plan, w) ? 0f : 2f)).ThenBy(w => w.x).ThenBy(w => w.y).First();
            _plumbing.Points.Add(new PipePoint { Type = PipePointType.Meter, Position = place });
        }

        public void ConnectAll() {
            PipePoint meter = _plumbing.Points.Find(p => p.Type == PipePointType.Meter), boiler = _plumbing.Points.Find(p => p.Type == PipePointType.Boiler), riser = _plumbing.Points.Find(p => p.Type == PipePointType.Riser);
            // На втором этаже всё питается от стояка
            Lay(_plumbing.Cold, meter ?? riser, p => p.HasCold, _ => 1f);
            Lay(_plumbing.Hot, boiler ?? riser, p => p.HasHot, c => _plumbing.Cold.ContainsKey(c) ? BesideColdCost : 1f);
        }

        private void Lay(Dictionary<Vector2Int, WireSides> pipes, PipePoint source, System.Func<PipePoint, bool> isUsed, System.Func<Vector2Int, float> getCost) {
            if (source == null) {
                return;
            }

            WallRouter router = new(_plan, pipes, source.Position, c => getCost(c) + (_plan.IsPassage(c) ? PassageCost : 0f));
            foreach (PipePoint point in _plumbing.Points.Where(p => p != source && isUsed(p)).OrderBy(p => (p.Position - source.Position).sqrMagnitude)) {
                router.Lay(point.Position);
            }
        }

        private static PipePoint GetSource(HousePlan plan) => plan.Plumbing.Points.Find(p => p.Type == PipePointType.Boiler) ?? plan.Plumbing.Points[0];

        private void AddPoint(PipePoint point) {
            _plan.Plumbing = _plumbing;
            _plumbing.Points.Add(point);
        }

        private static bool IsBesideOther(HashSet<Vector2Int> taken, Vector2Int cell) => Steps.Any(s => taken.Contains(cell + s));
    }
}
