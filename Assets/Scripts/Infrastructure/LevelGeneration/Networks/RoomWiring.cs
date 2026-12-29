using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Проводка одного хозяина: частного дома, квартиры, магазина или этажа школы. Розетки стоят там, где включены приборы,
    // и ещё по одной-две про запас, провода от всех точек сходятся к щитку
    public class RoomWiring {
        // Прибор включён в розетку не дальше этого, иначе ему ставят свою
        private const float CordLength = 3f;

        // Розетку лучше поставить на видной стене, даже если до неё чуть дальше
        private const float HiddenSocketPenalty = 2.5f;
        private const int SpareSocketDistance = 4;
        private const float SocketGap = 0.1f;

        // На экране спуск к розетке не должен проходить через лампу, по чужому спуску или стояку и вплотную к другой розетке
        private const float OverlapPenalty = 5f;

        // До лампы провод лучше вести вбок: идущий вниз по экрану похож на спуск по стене
        private const int LampStraightPenalty = 2;

        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public readonly WiringPlan Wiring = new();

        // Кабель от вводного щита к стоякам: розетка над ним казалась бы подключённой до щита
        public IReadOnlyDictionary<Vector2Int, WireSides> UnderFloor = new Dictionary<Vector2Int, WireSides>();

        private readonly HousePlan _plan;
        private readonly WallSpace _space;
        private readonly int _flat;

        // Если всё на одном автомате
        private readonly Circuits? _onlyCircuit;

        // Где уже стоят чужие розетки и щиты
        private readonly HashSet<Vector2Int> _reserved;
        private readonly Dictionary<RoomPlan, List<Vector2Int>> _roomWalls = new();

        public RoomWiring(HousePlan plan, WallSpace space, int flat = 0, Circuits? onlyCircuit = null, HashSet<Vector2Int> reserved = null) {
            _plan = plan;
            _space = space;
            _flat = flat;
            _onlyCircuit = onlyCircuit;
            _reserved = reserved ?? new HashSet<Vector2Int>();
        }

        public WirePoint AddPoint(WirePointType type, Vector2Int position, float height, bool isSeen, Circuits circuit, FurniturePlan device = null) {
            WirePoint point = new() { Type = type, Position = position, Height = height, IsSeen = isSeen, Device = device, Flat = _flat, Circuit = _onlyCircuit ?? circuit };
            Wiring.Points.Add(point);
            return point;
        }

        // Когда вся мебель и всё навесное на местах
        public void PlanPoints() {
            foreach (RoomPlan room in _plan.Rooms) {
                PlugDevices(room);
                AddSpareSockets(room);
            }

            foreach (WallItemPlan item in _plan.WallItems.Where(i => i.Type is WallItemType.Conditioner or WallItemType.KitchenHood)) {
                AddPoint(WirePointType.Fixed, item.Position, GetMiddle(item.Type), true, item.Type == WallItemType.KitchenHood ? Circuits.Kitchen : Circuits.Sockets);
            }

            foreach (Vector2Int lamp in _plan.CeilingLamps) {
                AddPoint(WirePointType.Lamp, lamp, WiringPlan.RunHeight, true, Circuits.Lamps);
            }
        }

        // Провода прокладывают последними, когда известны все точки. Сначала ввод, потом ближние к щитку, дальние подключаются к уже проложенному.
        // feeder — откуда к щитку приходит ток, если эта точка записана не здесь
        public void Connect(WirePoint source, WallRouter router, Vector2Int? feeder = null) {
            if (feeder is { } from) {
                router.Lay(from);
                Wiring.Feeder = from;
            }

            foreach (WirePoint point in Wiring.Points.Where(p => p != source).OrderBy(p => p.Type == WirePointType.Meter ? 0f : (p.Position - source.Position).sqrMagnitude).ToList()) {
                router.Lay(point.Type == WirePointType.Lamp ? LeadToWall(point.Position) : point.Position);
            }

            Wiring.Overhead.UnionWith(Wiring.Wires.Keys.Where(c => !_plan.Walls.Contains(c) && !_plan.IsPassage(c) && IsRoom(c)));
            SetLoads(source.Position, feeder);
        }

        public static float GetMiddle(WallItemType type) {
            WallItemShape shape = WallItemShapes.Get(type);
            return shape.Bottom + shape.Height / 2f;
        }

        // От каждой точки обратно к щитку: по этим клеткам идёт её ток
        private void SetLoads(Vector2Int source, Vector2Int? feeder) {
            Dictionary<Vector2Int, Vector2Int> previous = new() { [source] = source };
            Queue<Vector2Int> queue = new();
            queue.Enqueue(source);
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int step in Steps) {
                    if ((Wiring.Wires[cell] & WireSidesExtensions.GetSide(step)) != 0 && previous.TryAdd(cell + step, cell)) {
                        queue.Enqueue(cell + step);
                    }
                }
            }

            foreach (WirePoint point in Wiring.Points) {
                Load(point.Position, point.Circuit);
            }

            if (feeder is { } from) {
                Load(from, Circuits.Street);
            }

            void Load(Vector2Int cell, Circuits circuit) {
                Add(cell);
                while (cell != source) {
                    cell = previous[cell];
                    Add(cell);
                }

                void Add(Vector2Int at) => Wiring.Loads[at] = Wiring.Loads.GetValueOrDefault(at) | circuit;
            }
        }

        private void PlugDevices(RoomPlan room) {
            foreach (FurniturePlan device in _plan.Furniture.Where(f => IsElectric(f.Type) && room.Cells.Contains(f.Footprint.position)).OrderByDescending(f => f.Type == FurnitureType.KitchenStove)) {
                // Газовой плите ток нужен только для розжига
                WirePointType type = device.Type == FurnitureType.KitchenStove && !_plan.HasGas ? WirePointType.BigSocket : WirePointType.Socket;
                WirePoint socket = type == WirePointType.BigSocket ? null : GetSockets(room).Where(s => s.Type == type && GetDistance(device.Footprint, s.Position) <= CordLength).OrderBy(s => GetDistance(device.Footprint, s.Position)).FirstOrDefault();
                socket ??= AddSocket(room, type, w => GetDistance(device.Footprint, w), device);
                if (socket != null) {
                    Wiring.Devices[device] = socket;
                }
            }
        }

        private void AddSpareSockets(RoomPlan room) {
            int count = room.Type switch {
                RoomType.LivingRoom or RoomType.Shop => 3,
                RoomType.Kitchen or RoomType.Bedroom or RoomType.Study or RoomType.Workshop or RoomType.StaffRoom or RoomType.Classroom or RoomType.Corridor or RoomType.Canteen
                    or RoomType.CanteenKitchen or RoomType.Gym or RoomType.Library or RoomType.Playroom or RoomType.MusicHall or RoomType.MedicalRoom => 2,
                RoomType.Hall or RoomType.Landing or RoomType.Bathroom or RoomType.Garage or RoomType.Storeroom or RoomType.Dormitory or RoomType.Cloakroom or RoomType.ChangingRoom
                    or RoomType.Vestibule or RoomType.Laundry or RoomType.HeatPoint => 1,
                _ => 0
            };

            for (int i = GetSockets(room).Count(); i < count; i++) {
                List<Vector2Int> sockets = GetSockets(room).Select(s => s.Position).ToList();
                // В ванной — у раковины, в остальных комнатах — подальше от тех, что уже есть
                FurniturePlan sink = _plan.Furniture.Find(f => f.Type == FurnitureType.Sink && room.Type == RoomType.Bathroom && room.Cells.Contains(f.Footprint.position));
                AddSocket(room, WirePointType.Socket, w => sink != null ? GetDistance(sink.Footprint, w) : sockets.Count == 0 ? 0f : -Mathf.Min(SpareSocketDistance, sockets.Min(s => (s - w).magnitude)), null);
            }
        }

        private WirePoint AddSocket(RoomPlan room, WirePointType type, System.Func<Vector2Int, float> getDistance, FurniturePlan device) {
            WallItemType item = type == WirePointType.BigSocket ? WallItemType.BigSocket : WallItemType.Socket;
            HashSet<Vector2Int> taken = Wiring.Points.Where(p => p.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.Panel or WirePointType.Meter or WirePointType.WallLamp or WirePointType.MainBoard or WirePointType.FloorBoard or WirePointType.Riser).Select(p => p.Position).ToHashSet();
            // Перед вводным щитом под полом лежит кабель с улицы
            WirePoint mainBoard = Wiring.Points.Find(p => p.Type == WirePointType.MainBoard);
            Vector2Int? best = null;
            bool isBestSeen = false;
            float bestCost = float.MaxValue;
            foreach (Vector2Int wall in GetWalls(room)) {
                if (taken.Contains(wall) || _reserved.Contains(wall)) {
                    continue;
                }

                // Видна ли розетка, считать дорого: там, где она и видимая была бы хуже найденной, не проверяем
                float distance = getDistance(wall), overlap = IsOverlapping(wall) ? OverlapPenalty : 0f;
                if (distance + overlap >= bestCost) {
                    continue;
                }

                bool isSeen = room.Cells.Contains(wall + Vector2Int.down) && _space.IsFree(room, item, wall, 0, SocketGap);
                float cost = distance + (isSeen ? 0f : HiddenSocketPenalty) + overlap;
                if (cost < bestCost) {
                    (best, isBestSeen, bestCost) = (wall, isSeen, cost);
                }
            }

            if (best is not { } place) {
                return null;
            }

            if (isBestSeen) {
                _plan.WallItems.Add(new WallItemPlan { Type = item, Position = place });
            }

            Circuits circuit = type == WirePointType.BigSocket ? Circuits.Stove : room.Type is RoomType.Kitchen or RoomType.Bathroom or RoomType.Toilet or RoomType.CanteenKitchen ? Circuits.Kitchen : Circuits.Sockets;
            WirePoint socket = AddPoint(type, place, 0f, isBestSeen, circuit, device);
            socket.Room = room;
            return socket;

            static bool IsInColumn(Vector2Int other, Vector2Int wall) => other.x == wall.x && Mathf.Abs(other.y - wall.y) <= WiringPlan.RunHeight + 1;

            bool IsOverlapping(Vector2Int wall) {
                return UnderFloor.ContainsKey(wall) || taken.Contains(wall + Vector2Int.left) || taken.Contains(wall + Vector2Int.right)
                    || taken.Any(t => IsInColumn(t, wall)) || _reserved.Any(t => IsInColumn(t, wall)) || mainBoard != null && mainBoard.Position.x == wall.x && wall.y < mainBoard.Position.y
                    || _plan.CeilingLamps.Any(l => l.x == wall.x && wall.y >= l.y && wall.y <= l.y + WiringPlan.RunHeight);
            }
        }

        private List<Vector2Int> GetWalls(RoomPlan room) {
            if (!_roomWalls.TryGetValue(room, out List<Vector2Int> walls)) {
                HashSet<Vector2Int> found = new();
                foreach (Vector2Int cell in room.Cells) {
                    foreach (Vector2Int step in Steps) {
                        if (_plan.Walls.Contains(cell + step)) {
                            found.Add(cell + step);
                        }
                    }
                }

                _roomWalls[room] = walls = found.OrderBy(w => w.y).ThenBy(w => w.x).ToList();
            }

            return walls;
        }

        private bool IsRoom(Vector2Int cell) => _plan.GetRoom(cell) != null;

        private IEnumerable<WirePoint> GetSockets(RoomPlan room) {
            return Wiring.Points.Where(p => p.Type is WirePointType.Socket or WirePointType.BigSocket && Steps.Any(s => room.Cells.Contains(p.Position + s)));
        }

        private static float GetDistance(RectInt from, Vector2Int to) {
            int x = Mathf.Max(0, from.xMin - to.x, to.x - from.xMax + 1), y = Mathf.Max(0, from.yMin - to.y, to.y - from.yMax + 1);
            return x + y;
        }

        private static bool IsElectric(FurnitureType type) {
            return type is FurnitureType.Fridge or FurnitureType.KitchenStove or FurnitureType.WashingMachine or FurnitureType.TvTable or FurnitureType.TvTableBack
                or FurnitureType.ComputerDesk or FurnitureType.MicrowaveCabinet or FurnitureType.FloorLamp or FurnitureType.ShopFridge or FurnitureType.FreezerChest
                or FurnitureType.ShopCooler or FurnitureType.ShopCounter or FurnitureType.ShopCheckout or FurnitureType.PumpGroup;
        }

        // К лампе провод идёт над потолком от ближайшей стены
        private Vector2Int LeadToWall(Vector2Int lamp) {
            for (int length = 1;; length++) {
                foreach (Vector2Int step in Steps) {
                    int distance = step.x != 0 ? length : length - LampStraightPenalty;
                    if (distance < 1 || !_plan.Walls.Contains(lamp + step * distance)) {
                        continue;
                    }

                    for (int i = 0; i < distance; i++) {
                        Wiring.Wires.Connect(lamp + step * i, lamp + step * (i + 1));
                    }

                    return lamp + step * distance;
                }
            }
        }
    }
}
