using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Канализационный стояк и всё, что в него сливает на всех этажах: санузел, кухня или то и другое, если они за одной стеной
    public class DrainStack {
        private const float BadPlace = 30f, OuterWall = 12f, SamePlace = 1.5f, NearOther = 6f, SharedWall = 5f, BesideDoor = 2f, LooksLoop = 25f;

        private const int TooFar = 40, DoorCost = 6;

        private readonly List<DrainPoint> _points = new();
        private readonly HashSet<RoomPlan> _rooms = new();

        // Клетка стены, одна на всех этажах
        public Vector2Int Position { get; private set; }

        public int Top => _points.Max(p => p.Storey);

        public IEnumerable<DrainPoint> GetPoints(int storey) => _points.Where(p => p.Storey == storey);

        public static List<DrainStack> PlaceAll(HouseNetworkBuilder network, IEnumerable<DrainPoint> points) {
            List<DrainStack> stacks = new();
            // Сначала верхние этажи: на первом вместо квартиры бывает магазин
            foreach (var storey in points.GroupBy(p => p.Storey).OrderByDescending(g => g.Key)) {
                StoreyMap map = network.Storeys[storey.Key];
                foreach (List<DrainPoint> group in Split(map, storey.ToList())) {
                    HashSet<RoomPlan> rooms = group.Select(p => p.Room).ToHashSet();
                    DrainStack stack = stacks.Find(s => s.IsUnder(group, network.House.IsPublic));
                    if (stack == null) {
                        stack = new DrainStack();
                        stacks.Add(stack);
                    }

                    stack._points.AddRange(group);
                    stack._rooms.UnionWith(rooms);
                }
            }

            foreach (DrainStack stack in stacks) {
                stack.Place(network, stacks.Where(s => s != stack && s.Position != default).Select(s => s.Position).ToList());
            }

            return stacks;
        }

        // Приборы одного этажа, у которых стояк общий
        private static IEnumerable<List<DrainPoint>> Split(StoreyMap map, List<DrainPoint> points) {
            if (map.Plan.IsPublic) {
                // Ряд унитазов и ряд раковин у разных стен: у каждого ряда свой стояк
                return points.GroupBy(p => (p.Room, p.Wall)).Select(g => g.ToList());
            }

            List<List<DrainPoint>> groups = points.GroupBy(p => p.Room).Select(g => g.ToList()).ToList();
            foreach (List<DrainPoint> group in groups.OrderBy(g => IsSanitary(g[0].Room)).ToList()) {
                if (groups.Find(g => g != group && g[0].Room.Flat == group[0].Room.Flat && AreTogether(map, group[0].Room, g[0].Room)) is { } sanitary) {
                    sanitary.AddRange(group);
                    groups.Remove(group);
                }
            }

            return groups;
        }

        // Санузел всегда на одном стояке, стиральная машина из кладовки сливает туда же, а кухня — если она за стеной
        private static bool AreTogether(StoreyMap map, RoomPlan room, RoomPlan sanitary) {
            return IsSanitary(sanitary) && (room.Type != RoomType.Kitchen || map.GetWalls(room).Any(w => map.IsBeside(w, sanitary)));
        }

        private static bool IsSanitary(RoomPlan room) => room.Type is RoomType.Bathroom or RoomType.Toilet;

        // Те же комнаты этажом выше. В школе важна ещё и стена, у которой стоит ряд
        private bool IsUnder(List<DrainPoint> group, bool isPublic) {
            return group.Any(p => _rooms.Any(r => (p.Device == null || IsSanitary(p.Room) == IsSanitary(r)) && r.Bounds.Overlaps(p.Room.Bounds))) && (!isPublic || _points.Any(p => p.Wall == group[0].Wall));
        }

        private static bool IsOutside(StoreyMap map, Vector2Int cell) => map.GetRoom(cell) == null && !map.IsWall(cell) && !map.IsPassage(cell);

        // Канализация под порогом не проходит, пока её можно провести иначе
        public static System.Func<Vector2Int, int> GetCost(StoreyMap map, int flat) => c => map.GetCost(c, flat) + (map.IsPassage(c) ? DoorCost : 0);

        // Стояк на экране идёт вверх мимо прибора за ним, а труба к прибору — в обход комнаты: вместе похоже на кольцо
        private static bool IsLikeLoop(Vector2Int toDevice, int cost) {
            const int around = 4;
            return toDevice.y > 1 && toDevice.y <= WallsView.FULL_WALL_HEIGHT && Mathf.Abs(toDevice.x) <= 1 && cost > toDevice.y + around;
        }

        private void Place(HouseNetworkBuilder network, List<Vector2Int> others) {
            int top = Top;
            StoreyMap map = network.Storeys[top];
            int flat = _points.Find(p => p.Storey == top).Room.Flat;
            // Не по прямой, а сколько трубы уйдёт на самом деле: стояк в соседней стене бывает за дверью
            List<(DrainPoint Point, Dictionary<Vector2Int, int> Costs)> ways = _points.Select(p => (p, new PipeRouter(network.Storeys[p.Storey], Position, GetCost(network.Storeys[p.Storey], p.Room.Flat)).GetCosts(p.Position, TooFar))).ToList();
            float weight = _points.Sum(p => p.Weight);
            float GetScore(Vector2Int cell) {
                float score = ways.Sum(w => w.Costs.GetValueOrDefault(cell, TooFar) * w.Point.Weight) / weight;
                score += _points.Any(p => p.Position == cell) ? SamePlace : 0f;
                score += ways.Any(w => IsLikeLoop(w.Point.Position - cell, w.Costs.GetValueOrDefault(cell, TooFar))) ? LooksLoop : 0f;
                score += others.Contains(cell) ? BadPlace * 2f : others.Any(o => (o - cell).sqrMagnitude <= 1) ? NearOther : 0f;
                score += StoreyMap.Steps.Any(s => IsOutside(map, cell + s)) ? OuterWall : 0f;
                score += map.IsForeign(cell, flat) ? BadPlace : flat > 0 && map.IsShared(cell, flat) ? SharedWall : 0f;
                for (int storey = 0; storey <= top; storey++) {
                    score += (network.Storeys[storey].IsWall(cell) ? 0f : BadPlace * 100f) + (network.Storeys[storey].IsUnderWindow(cell) ? BadPlace : 0f);
                    score += StoreyMap.Steps.Any(s => network.Storeys[storey].IsPassage(cell + s)) ? BesideDoor : 0f;
                }

                return score;
            }

            Position = _points.Where(p => p.Storey == top).Select(p => p.Room).Distinct().SelectMany(map.GetWalls).Distinct().OrderBy(GetScore).ThenBy(w => w.x).ThenBy(w => w.y).First();
            foreach (DrainPoint sink in _points.Where(p => p.Device == null)) {
                sink.Position = network.Storeys[sink.Storey].GetWalls(sink.Room).Where(w => w != Position).OrderBy(w => (w - Position).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First();
            }
        }
    }
}
