using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Стояк холодной и горячей воды и всё, что от него питается: на каждом этаже квартира или комната с раковинами над такой же
    public class WaterColumn {
        // Под порогом труба лежит в полу, поэтому двери она лучше обойдёт
        private const float PassageCost = 5f;

        // Горячую ведут там, где уже лежит холодная
        private const float BesideColdCost = 0.6f;

        // Краны и счётчики не вплотную к стояку, чтобы их было видно по отдельности
        private const int MeterDistance = 2;
        private const float SideWallCost = 2f, OuterWallCost = 10f, BesideTapCost = 4f, FarRoomCost = 5f;

        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private readonly List<WaterUser> _users;
        private readonly List<HousePlan> _storeys;

        // Клетка стояка. Если все приборы на первом этаже, стояка нет и труба выходит из-под пола прямо к кранам
        public Vector2Int? Riser { get; private set; }
        public bool HasHot => _users.Any(u => u != null && u.Taps.Any(t => t.HasHot));

        // Куда приходит труба под полом
        public Vector2Int Bottom { get; private set; }

        // users — снизу вверх, null — на этом этаже воды здесь нет
        public WaterColumn(List<HousePlan> storeys, List<WaterUser> users) {
            _storeys = storeys;
            _users = users;
        }

        // taken — где на каждом этаже уже есть краны и стояки
        public void PlaceRiser(IReadOnlyList<HashSet<Vector2Int>> taken) {
            int top = _users.FindLastIndex(u => u != null);
            if (top == 0) {
                return;
            }

            List<HousePlan> passed = _storeys.Take(top + 1).ToList();
            List<WaterUser> users = _users.Where(u => u != null).ToList();
            Riser = users.SelectMany(u => u.Part.Plan.Walls).Distinct()
                .Where(w => passed.All(s => s.Walls.Contains(w)) && !taken.Any(t => t.Contains(w)))
                .OrderBy(w => users.Average(u => GetCost(u, w)) + (passed.Any(s => Steps.Any(d => !s.IsInside(w + d))) ? OuterWallCost : 0f))
                .ThenBy(w => w.x).ThenBy(w => w.y).First();
            Bottom = Riser.Value;
            foreach (HashSet<Vector2Int> storey in taken) {
                storey.Add(Bottom);
            }
        }

        public void ConnectAll(IReadOnlyList<HashSet<Vector2Int>> taken) {
            for (int i = 0; i < _storeys.Count; i++) {
                bool isPassed = Riser != null && _users.Skip(i).Any(u => u != null);
                if (_users[i] == null && !isPassed) {
                    continue;
                }

                PlumbingPlan plumbing = new();
                if (isPassed) {
                    float height = _users.Skip(i + 1).Any(u => u != null) ? WiringPlan.RunHeight : 0f;
                    plumbing.Points.Add(new PipePoint { Type = PipePointType.Riser, Position = Riser.Value, Height = (int)height, HasHot = HasHot });
                    plumbing.Cold[Riser.Value] = WireSides.None;
                    if (HasHot) {
                        plumbing.Hot[Riser.Value] = WireSides.None;
                    }
                }

                if (_users[i] == null) {
                    AddTo(_storeys[i], 0, plumbing);
                } else {
                    Connect(_users[i], plumbing, taken[i]);
                    AddTo(_storeys[i], _users[i].Part.Flat, plumbing);
                }
            }
        }

        private static void AddTo(HousePlan storey, int flat, PlumbingPlan plumbing) {
            storey.Plumbing ??= new PlumbingPlan();
            storey.Plumbing.Merge(plumbing);
            if (storey.IsApartments) {
                if (!storey.Plumbing.Flats.TryGetValue(flat, out PlumbingPlan known)) {
                    storey.Plumbing.Flats[flat] = known = new PlumbingPlan();
                }

                known.Merge(plumbing);
            }
        }

        private void Connect(WaterUser user, PlumbingPlan plumbing, HashSet<Vector2Int> taken) {
            HousePlan plan = user.Part.Plan;
            // Краны и счётчики у стояка, а если его нет, то у самих приборов
            Vector2Int place = plan.Walls.Where(w => !taken.Contains(w))
                .OrderBy(w => GetCost(user, w) + (Riser is { } riser ? Mathf.Abs((w - riser).magnitude - MeterDistance) * 3f : 0f)).ThenBy(w => w.x).ThenBy(w => w.y).First();
            taken.Add(place);
            PipePoint meter = new() { Type = PipePointType.Meter, Position = place, HasHot = user.Taps.Any(t => t.HasHot), Flat = user.Part.Flat };
            if (Riser == null) {
                Bottom = place;
            }

            plumbing.Points.Add(meter);
            plumbing.Points.AddRange(user.Taps);
            Lay(plumbing.Cold, t => t.HasCold, _ => 1f);
            if (meter.HasHot) {
                Lay(plumbing.Hot, t => t.HasHot, c => plumbing.Cold.ContainsKey(c) ? BesideColdCost : 1f);
            }

            void Lay(Dictionary<Vector2Int, WireSides> pipes, Func<PipePoint, bool> isUsed, Func<Vector2Int, float> getCost) {
                WallRouter router = new(user.Part.IsOpen, pipes, place, c => getCost(c) + (plan.Walls.Contains(c) ? 0f : PassageCost));
                if (Riser is { } riser) {
                    router.Lay(riser);
                }

                foreach (PipePoint tap in user.Taps.Where(isUsed).OrderBy(t => (t.Position - place).sqrMagnitude)) {
                    router.Lay(tap.Position);
                }
            }
        }

        // Ближе к приборам, в стене самой мокрой комнаты и не вплотную к крану
        private static float GetCost(WaterUser user, Vector2Int wall) {
            List<PipePoint> taps = user.MainTaps;
            float distance = taps.Average(t => (t.Position - wall).magnitude);
            bool isBesideTap = user.Taps.Any(t => (t.Position - wall).sqrMagnitude <= 1);
            bool isNear = Steps.Any(s => user.MainCells.Contains(wall + s));
            return distance + (isBesideTap ? BesideTapCost : 0f) + (isNear ? 0f : FarRoomCost) + (Taps.IsInHorizontalWall(user.Part.Plan, wall) ? 0f : SideWallCost);
        }
    }

    // Кому нужна вода на одном этаже
    public class WaterUser {
        public readonly HousePart Part;
        public readonly List<PipePoint> Taps;

        // Санузлы, а если их нет, то все комнаты с водой
        public readonly HashSet<Vector2Int> MainCells;
        public readonly List<PipePoint> MainTaps;

        public WaterUser(HousePlan storey, HousePart part) {
            Part = part;
            Taps = part.Plan.Furniture.Select(f => LevelGeneration.Taps.Get(storey, f)).Where(t => t != null).ToList();
            Taps.ForEach(t => t.Flat = part.Flat);
            List<RoomPlan> rooms = part.Plan.Rooms.Where(r => r.Type is RoomType.Bathroom or RoomType.Toilet).ToList();
            MainCells = (rooms.Count > 0 ? rooms : part.Plan.Rooms).SelectMany(r => r.Cells).ToHashSet();
            MainTaps = Taps.Where(t => MainCells.Contains(t.Device.Footprint.position)).ToList();
        }

        // Раковины соседей бывают спиной к спине, и краны пришлись бы на одно место в стене. Второй сдвигают на клетку вдоль неё
        public static HashSet<Vector2Int> SpreadTaps(IEnumerable<WaterUser> users) {
            HashSet<Vector2Int> taken = new();
            foreach (WaterUser user in users) {
                foreach (PipePoint tap in user.Taps) {
                    HousePlan plan = user.Part.Plan;
                    foreach (Vector2Int step in new[] { Vector2Int.zero, Vector2Int.up, Vector2Int.down, Vector2Int.right, Vector2Int.left }) {
                        if (plan.Walls.Contains(tap.Position + step) && !taken.Contains(tap.Position + step)) {
                            tap.Position += step;
                            break;
                        }
                    }

                    taken.Add(tap.Position);
                }
            }

            return taken;
        }
    }
}
