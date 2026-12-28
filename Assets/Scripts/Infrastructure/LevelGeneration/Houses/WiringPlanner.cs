using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Проводка отдельного дома, как её делают на самом деле: с улицы провод приходит к счётчику на стене, от него к щитку у входа,
    // оттуда внутри стен к розеткам и лампам. Розетки стоят там, где включены приборы, и ещё по одной-две про запас
    public class WiringPlanner {
        // Прибор включён в розетку не дальше этого, иначе ему ставят свою
        private const float CordLength = 3f;

        // Розетку лучше поставить на видной стене, даже если до неё чуть дальше
        private const float HiddenSocketPenalty = 2.5f;
        private const int SpareSocketDistance = 4;
        private const float SocketGap = 0.1f;

        // Над дверью провод ведут, только если иначе большой крюк
        private const float StepCost = 1f, PassageCost = 5f;

        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private readonly HousePlan _plan;
        private readonly WallSpace _space;
        private readonly WiringPlan _wiring = new();

        // Всё, до чего ток уже доходит от щитка
        private readonly HashSet<Vector2Int> _connected = new();

        // У дома, чья улица позади, провод с неё приходит к задней стене, и счётчика отсюда не видно
        private readonly bool _isStreetOnNorth;

        public WiringPlanner(HousePlan plan, bool isStreetOnNorth) {
            _plan = plan;
            _isStreetOnNorth = isStreetOnNorth;
            _space = new WallSpace(plan);
        }

        // До картин и полок: щитку место нужнее
        public void HangPanel() {
            PassagePlan entrance = _plan.Passages.Find(p => p.IsEntrance && !_plan.IsWorkshopEntrance(p));
            Vector2 door = entrance.Area.center;
            foreach (RoomPlan room in _plan.Rooms.Where(r => r.Type is not (RoomType.Bathroom or RoomType.Toilet)).OrderByDescending(r => r.Type == RoomType.Hall).ThenBy(r => (r.Bounds.center - door).sqrMagnitude)) {
                List<Vector2Int> places = _space.GetVisibleWalls(room).Where(w => _space.IsFree(room, WallItemType.ElectricPanel, w, 0)).ToList();
                if (places.Count > 0) {
                    Vector2Int place = places.OrderBy(p => (p + Vector2.one / 2f - door).sqrMagnitude).ThenBy(p => p.x).First();
                    _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.ElectricPanel, Position = place });
                    return;
                }
            }
        }

        // Когда вся мебель и всё навесное на местах
        public void PlanWires() {
            _plan.Wiring = _wiring;
            if (_plan.WallItems.Find(i => i.Type == WallItemType.ElectricPanel) is { } panel) {
                AddPoint(WirePointType.Panel, panel.Position, GetMiddle(panel.Type), true);
                HangMeter(panel.Position);
            }

            foreach (RoomPlan room in _plan.Rooms) {
                PlugDevices(room);
                AddSpareSockets(room);
            }

            foreach (WallItemPlan item in _plan.WallItems.Where(i => i.Type is WallItemType.Conditioner or WallItemType.KitchenHood)) {
                AddPoint(WirePointType.Fixed, item.Position, GetMiddle(item.Type), true);
            }

            foreach (Vector2Int lamp in _plan.CeilingLamps) {
                AddPoint(WirePointType.Lamp, lamp, 0f, true);
            }
        }

        // Стояк идёт там, где стены обоих этажей друг над другом, ближе к щитку. Лестницу он обходит
        public static void AddRiser(HousePlan lower, HousePlan upper) {
            WirePoint panel = lower.Wiring.Points.Find(p => p.Type == WirePointType.Panel);
            List<WirePoint> points = lower.Wiring.Points.Concat(upper.Wiring.Points).ToList();
            Vector2Int riser = lower.Walls.Where(w => upper.Walls.Contains(w) && !points.Any(p => IsTooClose(p, w))).OrderBy(w => (w - panel.Position).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First();
            foreach (HousePlan plan in new[] { lower, upper }) {
                plan.Wiring.Points.Add(new WirePoint { Type = WirePointType.Riser, Position = riser });
            }
        }

        // Значки в линзе не должны закрывать друг друга, а ящики шириной почти с клетку
        private static bool IsTooClose(WirePoint point, Vector2Int cell) {
            return (point.Position - cell).sqrMagnitude <= (point.Type is WirePointType.Panel or WirePointType.Meter ? 1 : 0);
        }

        // Провода прокладывают последними, когда известны все точки. Ближние к щитку первыми, дальние подключаются к уже проложенному
        public void ConnectAll() {
            WirePoint source = _wiring.Points.Find(p => p.Type == WirePointType.Panel) ?? _wiring.Points.Find(p => p.Type == WirePointType.Riser);
            if (source == null) {
                return;
            }

            _wiring.Wires[source.Position] = WireSides.None;
            _connected.Add(source.Position);
            foreach (WirePoint point in _wiring.Points.Where(p => p != source).OrderBy(p => p.Type == WirePointType.Meter ? 0f : (p.Position - source.Position).sqrMagnitude).ToList()) {
                Vector2Int end = point.Type == WirePointType.Lamp ? LeadToWall(point.Position) : point.Position;
                Lay(end);
            }

            _wiring.Overhead.UnionWith(_wiring.Wires.Keys.Where(c => !_plan.Walls.Contains(c)));
        }

        private void AddPoint(WirePointType type, Vector2Int position, float height, bool isSeen, FurniturePlan device = null) {
            _wiring.Points.Add(new WirePoint { Type = type, Position = position, Height = height, IsSeen = isSeen, Device = device });
        }

        private static float GetMiddle(WallItemType type) {
            WallItemShape shape = WallItemShapes.Get(type);
            return shape.Bottom + shape.Height / 2f;
        }

        // Счётчик на фасаде напротив щитка. Если там окна и двери, то на ближайшем свободном месте
        private void HangMeter(Vector2Int panel) {
            const float gap = 0.3f;
            List<Vector2Int> facade = _isStreetOnNorth ? new List<Vector2Int>() : _plan.Walls.Where(w => _space.IsFreeOutside(WallItemType.ElectricMeter, w, gap) && !IsAtPorch(w)).ToList();
            if (facade.Count == 0) {
                Vector2Int outside = _isStreetOnNorth ? Vector2Int.up : Vector2Int.down;
                Vector2Int outer = _plan.Walls.Where(w => w != panel && !_plan.IsInside(w + outside)).OrderBy(w => (w - panel).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First();
                AddPoint(WirePointType.Meter, outer, 0f, false);
                return;
            }

            Vector2Int place = facade.OrderBy(IsCorner).ThenBy(w => (w - panel).sqrMagnitude).ThenBy(w => w.x).First();
            _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.ElectricMeter, Position = place });
            AddPoint(WirePointType.Meter, place, WallItemShapes.Get(WallItemType.ElectricMeter).Bottom, true);
        }

        private bool IsCorner(Vector2Int wall) {
            return new[] { Vector2Int.left, Vector2Int.right }.Any(s => !_plan.Walls.Contains(wall + s) && !_plan.IsPassage(wall + s));
        }

        // У двери висят фонарь и номер дома, а на столбах держится козырёк
        private bool IsAtPorch(Vector2Int wall) {
            const int toNumber = 5, toLamp = 2;
            return _plan.Passages.Any(p => p.IsEntrance && p.Area.y == wall.y && wall.x >= p.Area.xMin - toNumber && wall.x < p.Area.xMax + toLamp);
        }

        private void PlugDevices(RoomPlan room) {
            foreach (FurniturePlan device in _plan.Furniture.Where(f => IsElectric(f.Type) && room.Cells.Contains(f.Footprint.position)).OrderByDescending(f => f.Type == FurnitureType.KitchenStove)) {
                WirePointType type = device.Type == FurnitureType.KitchenStove ? WirePointType.BigSocket : WirePointType.Socket;
                bool isPlugged = type == WirePointType.Socket && GetSockets(room).Any(s => s.Type == type && GetDistance(device.Footprint, s.Position) <= CordLength);
                if (!isPlugged) {
                    AddSocket(room, type, w => GetDistance(device.Footprint, w), device);
                }
            }
        }

        private void AddSpareSockets(RoomPlan room) {
            int count = room.Type switch {
                RoomType.LivingRoom => 3,
                RoomType.Kitchen or RoomType.Bedroom or RoomType.Study or RoomType.Workshop => 2,
                RoomType.Hall or RoomType.Landing or RoomType.Bathroom => 1,
                _ => 0
            };

            for (int i = GetSockets(room).Count(); i < count; i++) {
                List<Vector2Int> sockets = GetSockets(room).Select(s => s.Position).ToList();
                // В ванной — у раковины, в остальных комнатах — подальше от тех, что уже есть
                FurniturePlan sink = _plan.Furniture.Find(f => f.Type == FurnitureType.Sink && room.Type == RoomType.Bathroom && room.Cells.Contains(f.Footprint.position));
                AddSocket(room, WirePointType.Socket, w => sink != null ? GetDistance(sink.Footprint, w) : sockets.Count == 0 ? 0f : -Mathf.Min(SpareSocketDistance, sockets.Min(s => (s - w).magnitude)), null);
            }
        }

        private void AddSocket(RoomPlan room, WirePointType type, System.Func<Vector2Int, float> getDistance, FurniturePlan device) {
            WallItemType item = type == WirePointType.BigSocket ? WallItemType.BigSocket : WallItemType.Socket;
            HashSet<Vector2Int> taken = _wiring.Points.Where(p => p.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.Panel or WirePointType.Meter).Select(p => p.Position).ToHashSet();
            Vector2Int? best = null;
            bool isBestSeen = false;
            float bestCost = float.MaxValue;
            foreach (Vector2Int wall in _plan.Walls.Where(w => !taken.Contains(w) && Steps.Any(s => room.Cells.Contains(w + s))).OrderBy(w => w.y).ThenBy(w => w.x)) {
                bool isSeen = room.Cells.Contains(wall + Vector2Int.down) && _space.IsFree(room, item, wall, 0, SocketGap);
                float cost = getDistance(wall) + (isSeen ? 0f : HiddenSocketPenalty);
                if (cost < bestCost) {
                    (best, isBestSeen, bestCost) = (wall, isSeen, cost);
                }
            }

            if (best is not { } place) {
                return;
            }

            if (isBestSeen) {
                _plan.WallItems.Add(new WallItemPlan { Type = item, Position = place });
            }

            AddPoint(type, place, 0f, isBestSeen, device);
        }

        private IEnumerable<WirePoint> GetSockets(RoomPlan room) {
            return _wiring.Points.Where(p => p.Type is WirePointType.Socket or WirePointType.BigSocket && Steps.Any(s => room.Cells.Contains(p.Position + s)));
        }

        private static float GetDistance(RectInt from, Vector2Int to) {
            int x = Mathf.Max(0, from.xMin - to.x, to.x - from.xMax + 1), y = Mathf.Max(0, from.yMin - to.y, to.y - from.yMax + 1);
            return x + y;
        }

        private static bool IsElectric(FurnitureType type) {
            return type is FurnitureType.Fridge or FurnitureType.KitchenStove or FurnitureType.WashingMachine or FurnitureType.TvTable or FurnitureType.TvTableBack
                or FurnitureType.ComputerDesk or FurnitureType.MicrowaveCabinet or FurnitureType.FloorLamp;
        }

        // К лампе провод идёт над потолком от ближайшей стены
        private Vector2Int LeadToWall(Vector2Int lamp) {
            for (int distance = 1;; distance++) {
                foreach (Vector2Int step in Steps) {
                    if (!_plan.Walls.Contains(lamp + step * distance)) {
                        continue;
                    }

                    for (int i = 0; i < distance; i++) {
                        _wiring.Connect(lamp + step * i, lamp + step * (i + 1));
                    }

                    return lamp + step * distance;
                }
            }
        }

        // Кратчайший путь по стенам от точки до уже проложенного провода
        private void Lay(Vector2Int end) {
            Dictionary<Vector2Int, float> costs = new() { [end] = 0f };
            Dictionary<Vector2Int, Vector2Int> next = new();
            HashSet<Vector2Int> done = new();
            while (true) {
                Vector2Int? closest = null;
                foreach ((Vector2Int cell, float cost) in costs) {
                    if (!done.Contains(cell) && (closest == null || cost < costs[closest.Value])) {
                        closest = cell;
                    }
                }

                if (closest is not { } current) {
                    return;
                }

                if (_connected.Contains(current)) {
                    while (next.TryGetValue(current, out Vector2Int previous)) {
                        _wiring.Connect(current, previous);
                        _connected.Add(previous);
                        current = previous;
                    }

                    return;
                }

                done.Add(current);
                foreach (Vector2Int step in Steps) {
                    Vector2Int neighbour = current + step;
                    bool isPassage = _plan.IsPassage(neighbour);
                    float cost = costs[current] + (isPassage ? PassageCost : StepCost);
                    if ((isPassage || _plan.Walls.Contains(neighbour)) && !done.Contains(neighbour) && cost < costs.GetValueOrDefault(neighbour, float.MaxValue)) {
                        costs[neighbour] = cost;
                        next[neighbour] = current;
                    }
                }
            }
        }
    }
}
