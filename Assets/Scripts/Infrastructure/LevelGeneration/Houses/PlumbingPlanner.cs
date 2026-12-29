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

        // Кран ставят на стене не дальше этого от прибора
        private const int MaxToWall = 3;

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
                if (GetTap(device) is { } tap) {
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
                .OrderBy(w => !IsInHorizontalWall(lower, w))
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
                .OrderBy(w => (w - near).magnitude + (IsBesideOther(taken, w) ? 4f : 0f) + (IsInHorizontalWall(_plan, w) ? 0f : 2f)).ThenBy(w => w.x).ThenBy(w => w.y).First();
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

        private static bool IsInHorizontalWall(HousePlan plan, Vector2Int wall) {
            return plan.Walls.Contains(wall + Vector2Int.left) && plan.Walls.Contains(wall + Vector2Int.right) && !plan.Walls.Contains(wall + Vector2Int.up) && !plan.Walls.Contains(wall + Vector2Int.down);
        }

        private static bool IsBesideOther(HashSet<Vector2Int> taken, Vector2Int cell) => Steps.Any(s => taken.Contains(cell + s));

        // Где у прибора смеситель, снято с рисунков. Кран ставят на ближней к нему стене
        private PipePoint GetTap(FurniturePlan device) {
            Vector2 mixer;
            int height = 1;
            bool hasHot = true;
            switch (device.Type) {
                case FurnitureType.Kitchen:
                    mixer = new Vector2(2.75f, 3.45f);
                    break;
                case FurnitureType.Bath:
                    mixer = new Vector2(0.12f, 1.2f);
                    break;
                case FurnitureType.Shower:
                    mixer = new Vector2(1.22f, 2.95f);
                    break;
                case FurnitureType.Sink:
                    mixer = new Vector2(0.12f, 2f);
                    break;
                case FurnitureType.Toilet:
                    (mixer, height, hasHot) = (new Vector2(0.2f, 0.9f), 0, false);
                    break;
                case FurnitureType.WashingMachine:
                    (mixer, hasHot) = (new Vector2(0.5f, 2.4f), false);
                    break;
                default:
                    return null;
            }

            RectInt place = device.Footprint;
            if (device.IsMirrored) {
                mixer.x = place.width - mixer.x;
            }

            Vector2Int cell = new(place.xMin + Mathf.FloorToInt(mixer.x), place.yMax - 1);
            Vector2Int side = device.IsMirrored ? Vector2Int.right : Vector2Int.left;
            Vector2Int[] directions = device.Type switch {
                // Смеситель на торце: если за ним стена, трубы в ней
                FurnitureType.Bath => new[] { side, device.Wall == Side.South ? Vector2Int.down : Vector2Int.up },
                FurnitureType.Sink or FurnitureType.Toilet => new[] { side },
                _ => new[] { Vector2Int.up }
            };
            if (device.Type == FurnitureType.Bath) {
                cell.y = place.yMin;
            }

            if (device.Type == FurnitureType.Shower) {
                // Рядом со смесителем, а не за ним: иначе шланги ложатся на трубы
                cell -= side;
            }

            // У торца ванны стена только вплотную, иначе труба вышла бы посреди комнаты
            Vector2Int? wall = directions.Select((d, i) => FindWall(cell, d, directions.Length > 1 && i == 0 ? 1 : MaxToWall)).FirstOrDefault(w => w != null);
            if (wall == null) {
                return null;
            }

            // К борту ванны от задней стены вода подходит понизу
            if (device.Type == FurnitureType.Bath && wall.Value.y >= place.yMax) {
                height = 0;
            }

            // В боковой стене подъём сливается с магистралью: кран стоит прямо на ней, иначе под ним висит хвост трубы
            Vector2Int above = wall.Value + Vector2Int.up * height;
            if (device.Type == FurnitureType.Bath && wall.Value.y == cell.y) {
                height = 0;
            } else if (height > 0 && !IsInHorizontalWall(_plan, wall.Value) && _plan.Walls.Contains(above)) {
                (wall, height) = (above, 0);
            }

            return new PipePoint { Type = PipePointType.Tap, Position = wall.Value, Height = height, HasHot = hasHot, Device = device, Mixer = device.Position + mixer - Vector2.one / 2f };
        }

        private Vector2Int? FindWall(Vector2Int cell, Vector2Int direction, int distance) {
            for (int i = 1; i <= distance; i++) {
                if (_plan.Walls.Contains(cell + direction * i)) {
                    return cell + direction * i;
                }
            }

            return null;
        }
    }
}
