using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Ведёт трубы подвала: под потолком выше головы, прямыми кусками, мимо всего, что уже занято
    public class BasementRouter {
        // Ниже этих высот труба над проходом не висит
        private const float LowestAbove = 4.1875f, HeightStep = 0.25f;
        private const int Heights = 7;
        private const float DoorHeight = 4f;
        private const float CornerCost = 0.5f;

        // Дальше к чужой ветке не сворачивают
        private const float MaxToBranch = 5f;

        private static readonly float[] Shifts = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f, 1f, -1f, 1.5f, -1.5f, 2f, -2f, 3f, -3f };

        private readonly BasementSpace _space;
        private readonly RectInt _mains;
        private readonly BasementAxes _axes;
        private readonly List<BasementPipe> _pipes = new();

        public BasementRouter(HousePlan basement, BasementAxes axes) {
            _axes = axes;
            _space = new BasementSpace(axes.IsUpright);
            _mains = basement.Mains;
            // Над лестницей проём в потолке, а в шахте лифта трубам делать нечего
            foreach (RectInt area in basement.Stairs.Select(s => s.Area).Concat(basement.Rooms.Where(r => r.Type == RoomType.LiftShaft).Select(r => r.Bounds))) {
                AddObstacle(area, WallsView.FULL_WALL_HEIGHT);
            }

            foreach (PassagePlan passage in basement.Passages) {
                AddObstacle(passage.Area, DoorHeight);
            }

            foreach (FurniturePlan item in basement.Furniture.Where(f => !FurnitureShapes.IsFlat(f.Type))) {
                AddObstacle(item.Footprint, BasementDevice.GetTop(item));
            }
        }

        private void AddObstacle(RectInt area, float height) {
            Vector3 a = _axes.ToAxes(new Vector3(area.xMin - 0.5f, area.yMin - 0.5f, 0f)), b = _axes.ToAxes(new Vector3(area.xMax - 0.5f, area.yMax - 0.5f, height));
            _space.AddObstacle(Vector3.Min(a, b), Vector3.Max(a, b));
        }

        // Место под магистраль занято сразу по всей длине: ветки обойдут её, даже пока она не проложена
        public void Reserve(BasementMain main, float from, float to) {
            _space.Add(main.Pipe, new[] { new Vector3(from, main.Across, main.Height), new Vector3(to, main.Across, main.Height) });
        }

        // Все ветки подключены: магистраль ложится от первой до последней
        public void Finish(BasementMain main) {
            if (!main.IsUsed) {
                return;
            }

            main.Pipe.Way = main.GetWay();
            if (main.Pipe.Way.Length > 1) {
                _pipes.Add(main.Pipe);
            }
        }

        // От стояка или патрубка до магистрали либо до её ветки по соседству.
        public BasementPipe AddBranch(BasementMain main, PipeStart start, PipeThickness thickness) {
            BasementPipe pipe = Create(main, thickness, start.End);
            var ways = GetWaysToMain(main, start.Point).Select(w => (start.Lead(w), main.Pipe)).Concat(main.Branches.SelectMany(b => GetWaysToBranch(b, start.Point).Select(w => (start.Lead(w), b)))).ToList();
            (Vector3[] way, BasementPipe joined) = Pick(pipe, ways);
            pipe.Way = way;
            Add(pipe);
            main.Branches.Add(pipe);
            if (joined == main.Pipe) {
                main.AddTap(pipe.Way[^1].x);
            }

            return pipe;
        }

        // Перемычка между двумя магистралями. near — где вдоль дома ей лучше встать
        public void AddBridge(BasementMain from, BasementMain to, float near, PipeThickness thickness) {
            BasementPipe pipe = Create(to, thickness, PipeEnd.Joint);
            IEnumerable<float> places = Enumerable.Range(0, 24).Select(i => near + (i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * 0.5f);
            (pipe.Way, _) = Pick(pipe, places.SelectMany(p => GetWaysToMain(to, from.GetPoint(p)).Select(w => (w, to.Pipe))).ToList(), from.Pipe);
            Add(pipe);
            from.AddTap(pipe.Way[0].x);
            to.AddTap(pipe.Way[^1].x);
        }

        // Перемычка к готовой трубе: к точке target на ней
        public void AddBridge(BasementMain from, BasementPipe to, Vector3 target, PipeThickness thickness) {
            BasementPipe pipe = Create(from, thickness, PipeEnd.Joint);
            (pipe.Way, _) = Pick(pipe, Shifts.SelectMany(s => GetWays(from.GetPoint(target.x + s), target, new[] { target.z })).Select(w => (w, to)).ToList(), from.Pipe);
            Add(pipe);
            from.AddTap(pipe.Way[0].x);
        }

        // От ввода к патрубку или к щиту первого этажа
        public void Connect(NetworkKind kind, bool isReturn, PipeThickness thickness, PipeStart start, Vector3 to, PipeEnd end = PipeEnd.Device) {
            BasementPipe pipe = new() { Kind = kind, IsReturn = isReturn, Thickness = thickness, Start = start.End, End = end };
            (pipe.Way, _) = Pick(pipe, GetWays(start.Point, to, GetHeights()).Select(w => (start.Lead(w), (BasementPipe)null)).ToList());
            Add(pipe);
        }

        // Готовый путь
        public void Add(BasementPipe pipe) {
            _pipes.Add(pipe);
            _space.Add(pipe, pipe.Way);
        }

        public IReadOnlyList<BasementPipe> Pipes => _pipes;

        private static BasementPipe Create(BasementMain main, PipeThickness thickness, PipeEnd start) => new() { Kind = main.Pipe.Kind, IsReturn = main.Pipe.IsReturn, Thickness = thickness, Start = start, End = PipeEnd.Joint };

        // Самый короткий путь, на котором никого не задеть
        private (Vector3[], BasementPipe) Pick(BasementPipe pipe, List<(Vector3[] way, BasementPipe target)> ways, BasementPipe source = null) {
            (Vector3[] way, BasementPipe target) best = default;
            float bestCost = float.MaxValue;
            foreach ((float length, Vector3[] way, BasementPipe target) in ways.Select(w => (GetLength(w.way), w.way, w.target)).OrderBy(w => w.Item1)) {
                if (length >= bestCost) {
                    break;
                }

                float cost = length + _space.GetCost(pipe, way, new[] { target, source }, bestCost - length);
                if (cost < bestCost) {
                    (best, bestCost) = ((way, target), cost);
                }
            }

            return best;
        }

        private static float GetLength(Vector3[] way) {
            float length = (way.Length - 2) * CornerCost;
            for (int i = 1; i < way.Length; i++) {
                length += (way[i] - way[i - 1]).magnitude;
            }

            return length;
        }

        private IEnumerable<Vector3[]> GetWaysToMain(BasementMain main, Vector3 from) {
            float low = _axes.GetAlong(_mains.min), high = _axes.GetAlong(_mains.max - Vector2Int.one);
            // Стояк в торцевой стене: магистраль до неё не доходит
            float start = Mathf.Clamp(from.x, low, high), drop = main.Front is { } front ? _axes.IsInPipeWall(from.y) ? from.y : front : main.Across;
            IEnumerable<float> heights = main.Height >= LowestAbove ? GetHeights().Append(main.Height) : GetHeights();
            foreach (float shift in Shifts.Where(s => start + s >= low - 0.25f && start + s <= high + 0.25f)) {
                Vector3 joint = main.GetPoint(start + shift);
                foreach (Vector3[] way in GetWays(from, new Vector3(joint.x, drop, joint.z), heights)) {
                    yield return Clean(way.Append(joint));
                }
            }
        }

        private static IEnumerable<Vector3[]> GetWaysToBranch(BasementPipe branch, Vector3 from) {
            for (int i = 1; i < branch.Way.Length; i++) {
                Vector3 a = branch.Way[i - 1], b = branch.Way[i];
                if (a.y != b.y && a.z >= LowestAbove && Mathf.Abs(a.x - from.x) <= MaxToBranch && from.y >= Mathf.Min(a.y, b.y) && from.y <= Mathf.Max(a.y, b.y)) {
                    yield return Clean(new[] { from, new Vector3(from.x, from.y, a.z), new Vector3(a.x, from.y, a.z) });
                }
            }
        }

        private static IEnumerable<float> GetHeights() => Enumerable.Range(0, Heights).Select(i => LowestAbove + i * HeightStep);

        // Подняться или опуститься до высоты, на ней один поворот, и к цели
        private static IEnumerable<Vector3[]> GetWays(Vector3 from, Vector3 to, IEnumerable<float> heights) {
            foreach (float height in heights) {
                Vector3 up = new(from.x, from.y, height), down = new(to.x, to.y, height);
                yield return Clean(new[] { from, up, new Vector3(to.x, from.y, height), down, to });
                if (from.x != to.x && from.y != to.y) {
                    yield return Clean(new[] { from, up, new Vector3(from.x, to.y, height), down, to });
                }
            }
        }

        // Без точек, в которых труба не поворачивает
        public static Vector3[] Clean(IEnumerable<Vector3> points) {
            List<Vector3> way = new();
            foreach (Vector3 point in points) {
                if (way.Count > 0 && way[^1] == point) {
                    continue;
                }

                if (way.Count > 1 && IsStraight(way[^2], way[^1], point)) {
                    way.RemoveAt(way.Count - 1);
                }

                way.Add(point);
            }

            return way.ToArray();
        }

        private static bool IsStraight(Vector3 a, Vector3 b, Vector3 c) => a.x == b.x && b.x == c.x && a.y == b.y && b.y == c.y || a.x == b.x && b.x == c.x && a.z == b.z && b.z == c.z || a.y == b.y && b.y == c.y && a.z == b.z && b.z == c.z;
    }
}
