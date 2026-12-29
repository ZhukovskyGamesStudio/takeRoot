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
        private const float CornerCost = 1.5f;

        // Спуск перед трубами на стене прохода: половина самой толстой из них
        private const float ToWallPipes = 6f / 32f;

        // Дальше к чужой ветке не сворачивают
        private const float MaxToBranch = 5f;

        private static readonly float[] Shifts = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f, 1f, -1f, 1.5f, -1.5f, 2f, -2f, 3f, -3f };

        private static readonly float[] Detours = { 0.5f, -0.5f, 1f, -1f }, NoDetours = { };

        private readonly BasementSpace _space;
        private readonly RectInt _mains;

        // Вдоль и поперёк
        private readonly Vector2Int _size;
        private readonly BasementAxes _axes;
        private readonly List<BasementPipe> _pipes = new();
        private readonly List<Route> _routes = new();
        private readonly Dictionary<Vector3, BasementPipe> _risers = new();

        // Обходы ищем, только когда прямого пути нет
        private bool _isDetouring;

        // Проложенная труба и все пути, которыми она могла бы пройти
        private class Route {
            public BasementPipe Pipe, Source, Joined;
            public System.Func<IEnumerable<(Vector3[] Way, BasementPipe Target)>> GetWays;
        }

        public BasementRouter(HousePlan basement, BasementAxes axes) {
            _axes = axes;
            _space = new BasementSpace(axes.IsUpright);
            _mains = basement.Mains;
            _size = axes.IsUpright ? new Vector2Int(basement.Size.y, basement.Size.x) : basement.Size;
            // Над лестницей проём в потолке, а в шахте лифта трубам делать нечего
            foreach (RectInt area in basement.Stairs.Select(s => s.Area).Concat(basement.Rooms.Where(r => r.Type == RoomType.LiftShaft).Select(r => r.Bounds))) {
                AddObstacle(area, WallsView.FULL_WALL_HEIGHT);
            }

            foreach (PassagePlan passage in basement.Passages) {
                AddObstacle(passage.Area, DoorHeight);
                // Над дверью в стене, которую видно, висит табличка
                if (passage.Area.width > passage.Area.height) {
                    AddView(passage.Area, DoorHeight, WallsView.FULL_WALL_HEIGHT);
                }
            }

            foreach (WallItemPlan item in basement.WallItems) {
                WallItemShape shape = WallItemShapes.Get(item.Type);
                AddView(new RectInt(item.Position, new Vector2Int(shape.Width, 1)), shape.Bottom, shape.Bottom + shape.Height);
            }

            foreach (Vector2Int cell in basement.Walls.Concat(basement.Passages.SelectMany(p => p.Area.GetCells()))) {
                _space.AddWall(axes.IsUpright ? new Vector2Int(cell.y, cell.x) : cell);
            }

            foreach (FurniturePlan item in basement.Furniture.Where(f => !FurnitureShapes.IsFlat(f.Type))) {
                AddObstacle(item.Footprint, BasementDevice.GetTop(item));
            }
        }

        private void AddObstacle(RectInt area, float height) {
            (Vector3 min, Vector3 max) = GetBox(area, 0f, height);
            _space.AddObstacle(min, max);
        }

        private void AddView(RectInt area, float from, float to) {
            // Рисунок стены стоит на её лице
            float face = area.yMin - 0.5f;
            Vector3 a = _axes.ToAxes(new Vector3(area.xMin - 0.5f, face, from)), b = _axes.ToAxes(new Vector3(area.xMax - 0.5f, face, to));
            _space.AddView(Vector3.Min(a, b), Vector3.Max(a, b));
        }

        private (Vector3, Vector3) GetBox(RectInt area, float from, float to) {
            Vector3 a = _axes.ToAxes(new Vector3(area.xMin - 0.5f, area.yMin - 0.5f, from)), b = _axes.ToAxes(new Vector3(area.xMax - 0.5f, area.yMax - 0.5f, to));
            return (Vector3.Min(a, b), Vector3.Max(a, b));
        }

        // Место под магистраль занято сразу по всей длине: ветки обойдут её, даже пока она не проложена
        public void Reserve(BasementMain main, float from, float to) {
            _space.Add(main.Pipe, new[] { new Vector3(from, main.Across, main.Height), new Vector3(to, main.Across, main.Height) });
        }

        // Все ветки подключены: магистраль ложится от первой до последней
        public void Finish(BasementMain main) {
            main.TakeTaps();
            if (!main.IsUsed) {
                return;
            }

            main.Pipe.Way = main.GetWay();
            if (main.Pipe.Way.Length > 1) {
                _pipes.Add(main.Pipe);
            } else {
                Trim(main);
            }
        }

        // До магистрали дошла одна ветка, а остальные подключились к ней: дальше них труба не нужна
        private static void Trim(BasementMain main) {
            List<BasementPipe> direct = main.Branches.Where(b => b.Way[^1] == main.Pipe.Way[0]).ToList();
            if (direct.Count != 1) {
                return;
            }

            List<Vector3> way = direct[0].Way.ToList();
            while (way.Count > 1) {
                Vector3 from = way[^2], to = way[^1];
                List<Vector3> joints = main.Branches.Where(b => b != direct[0]).Select(b => b.Way[^1]).Where(j => (j - from).magnitude + (to - j).magnitude < (to - from).magnitude + 0.01f).ToList();
                if (joints.Count > 0) {
                    way[^1] = joints.OrderByDescending(j => (j - from).magnitude).First();
                    direct[0].Way = Clean(way);
                    return;
                }

                way.RemoveAt(way.Count - 1);
            }
        }

        // От стояка или патрубка до магистрали либо до её ветки по соседству
        public BasementPipe AddBranch(BasementMain main, PipeStart start, PipeThickness thickness) {
            BasementPipe pipe = Create(main, thickness, start.End);
            main.Branches.Add(pipe);
            float radius = BasementSpace.GetRadius(pipe.Kind, thickness);
            Lay(new Route { Pipe = pipe, GetWays = () => GetWaysToMain(main, start.Point, radius).Select(w => (start.Lead(w), main.Pipe)).Concat(main.Branches.Where(b => b != pipe && b.Way != null && b.Start != PipeEnd.Joint).SelectMany(b => GetWaysToBranch(b, start.Point).Select(w => (start.Lead(w), b)))) }, start.Point);
            return pipe;
        }

        // Перемычка между двумя магистралями. near — где вдоль дома ей лучше встать
        public void AddBridge(BasementMain from, BasementMain to, float near, PipeThickness thickness) {
            BasementPipe pipe = Create(to, thickness, PipeEnd.Joint);
            from.Branches.Add(pipe);
            to.Branches.Add(pipe);
            float radius = BasementSpace.GetRadius(pipe.Kind, thickness);
            Lay(new Route { Pipe = pipe, Source = from.Pipe, GetWays = () => Enumerable.Range(0, 24).Select(i => near + (i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * 0.5f).SelectMany(p => GetWaysToMain(to, from.GetPoint(p), radius)).Select(w => (w, to.Pipe)) }, from.GetPoint(near));
        }

        // Перемычка к готовой трубе: к её первому повороту
        public void AddBridge(BasementMain from, BasementPipe to, PipeThickness thickness) {
            BasementPipe pipe = Create(from, thickness, PipeEnd.Joint);
            from.Branches.Add(pipe);
            Lay(new Route { Pipe = pipe, Source = from.Pipe, GetWays = () => Shifts.SelectMany(s => GetWays(from.GetPoint(to.Way[1].x + s), to.Way[1], GetHeights().Append(to.Way[1].z).Append(from.Height))).Select(w => (w, to)) }, from.GetPoint(to.Way[1].x));
        }

        // От ввода к патрубку или к щиту первого этажа
        public void Connect(NetworkKind kind, bool isReturn, PipeThickness thickness, PipeStart start, Vector3 to, PipeEnd end = PipeEnd.Device) {
            BasementPipe pipe = new() { Kind = kind, IsReturn = isReturn, Thickness = thickness, Start = start.End, End = end };
            Lay(new Route { Pipe = pipe, GetWays = () => GetWays(start.Point, to, GetHeights()).Select(w => (start.Lead(w), (BasementPipe)null)) }, start.Point);
        }

        // Здесь будет стояк: у потолка мимо него обойдут и те, кто ляжет раньше
        public void ReserveRiser(NetworkKind kind, PipeThickness thickness, Vector3 top) {
            const float length = 0.75f;
            if (!_risers.ContainsKey(top)) {
                BasementPipe pipe = _risers[top] = new BasementPipe { Kind = kind, Thickness = thickness };
                _space.Add(pipe, new[] { top, top + Vector3.back * length });
            }
        }

        // Готовый путь
        public void Add(BasementPipe pipe) {
            _pipes.Add(pipe);
            _space.Add(pipe, pipe.Way);
        }

        // Не упрётся ли ввод в проём или оборудование
        public bool IsFree(Vector3 from, Vector3 to) => _space.GetHits(new BasementPipe { Kind = NetworkKind.Heat, Thickness = PipeThickness.Big }, new[] { from, to }).Count == 0;

        // Ещё раз разводит те, что всё-таки столкнулись: теперь известны все
        public void Settle() {
            const int rounds = 3;
            for (int i = 0; i < rounds; i++) {
                List<Route> bad = _routes.Where(r => GetHits(r).Count > 0).ToList();
                if (bad.Count == 0) {
                    return;
                }

                bad.ForEach(Untangle);
            }
        }

        private void Lay(Route route, Vector3 start) {
            if (_risers.Remove(start, out BasementPipe riser)) {
                _space.Remove(riser);
            }

            _routes.Add(route);
            _pipes.Add(route.Pipe);
            Pick(route);
            if (GetHits(route).Count > 0) {
                Untangle(route);
            }
        }

        // Уступает дорогу тот, кто лёг раньше, если от этого столкновений станет меньше
        private void Untangle(Route route) {
            List<BasementPipe> hits = GetHits(route);
            List<Route> others = _routes.Where(r => r != route && hits.Contains(r.Pipe)).ToList(), all = others.Prepend(route).ToList();
            foreach (List<Route> moved in others.SelectMany(o => new[] { new List<Route> { route, o }, new List<Route> { o, route } }).Append(all)) {
                if (moved.Any(HasBranches)) {
                    continue;
                }

                List<(Vector3[] Way, BasementPipe Joined)> old = moved.Select(r => (r.Pipe.Way, r.Joined)).ToList();
                int before = moved.Sum(r => GetHits(r).Count);
                moved.ForEach(r => _space.Remove(r.Pipe));
                moved.ForEach(r => Pick(r, true));
                int after = moved.Sum(r => GetHits(r).Count);
                if (after == 0) {
                    return;
                }

                if (after >= before) {
                    for (int i = 0; i < moved.Count; i++) {
                        _space.Remove(moved[i].Pipe);
                        (moved[i].Pipe.Way, moved[i].Joined) = old[i];
                        _space.Add(moved[i].Pipe, moved[i].Pipe.Way);
                    }
                }
            }
        }

        private bool HasBranches(Route route) => _routes.Any(r => r.Joined == route.Pipe);

        private List<BasementPipe> GetHits(Route route) => _space.GetHits(route.Pipe, route.Pipe.Way, route.Joined, route.Source);

        public IReadOnlyList<BasementPipe> Pipes => _pipes;

        private static BasementPipe Create(BasementMain main, PipeThickness thickness, PipeEnd start) => new() { Kind = main.Pipe.Kind, IsReturn = main.Pipe.IsReturn, Thickness = thickness, Start = start, End = PipeEnd.Joint };

        // Самый короткий путь, на котором никого не задеть
        private void Pick(Route route, bool isUntangling = false) {
            _isDetouring = isUntangling;
            float cost = Find(route, float.MaxValue);
            if (cost - GetLength(route.Pipe.Way) >= BasementSpace.BadCost && !isUntangling) {
                _isDetouring = true;
                Find(route, cost);
            }

            _space.Add(route.Pipe, route.Pipe.Way);
        }

        // Дороже bestCost не нужен. Возвращает, во что обошёлся найденный
        private float Find(Route route, float bestCost) {
            List<(Vector3[] Way, BasementPipe Target)> all = route.GetWays().ToList(), ways = all.Where(w => w.Way.All(IsInside)).ToList();
            // Некуда деться: лучше труба за краем, чем дом без трубы
            ways = ways.Count > 0 ? ways : all;
            _space.Focus(ways.Min(w => w.Way.Min(p => p.x)), ways.Max(w => w.Way.Max(p => p.x)));
            foreach ((float length, Vector3[] way, BasementPipe target) in ways.Select(w => (GetLength(w.Way), w.Way, w.Target)).OrderBy(w => w.Item1)) {
                if (length >= bestCost) {
                    break;
                }

                float cost = length + _space.GetCost(route.Pipe, way, target, route.Source, bestCost - length);
                if (cost < bestCost) {
                    (route.Pipe.Way, route.Joined, bestCost) = (way, target, cost);
                }
            }

            return bestCost;
        }

        private bool IsInside(Vector3 point) {
            const float gap = 0.5f;
            return point.x > -gap && point.y > -gap && point.x < _size.x - 1f + gap && point.y < _size.y - 1f + gap;
        }

        private static float GetLength(Vector3[] way) {
            float length = (way.Length - 2) * CornerCost;
            for (int i = 1; i < way.Length; i++) {
                length += (way[i] - way[i - 1]).magnitude;
            }

            return length;
        }

        private IEnumerable<Vector3[]> GetWaysToMain(BasementMain main, Vector3 from, float radius) {
            float low = _axes.GetAlong(_mains.min), high = _axes.GetAlong(_mains.max - Vector2Int.one);
            // Стояк в торцевой стене: магистраль до неё не доходит
            float start = Mathf.Clamp(from.x, low, high), drop = !main.IsOnWall ? main.Across : _axes.IsInPipeWall(from.y) ? from.y : main.Across + _axes.Inward * (radius + ToWallPipes);
            IEnumerable<float> heights = main.Height >= LowestAbove ? GetHeights().Append(main.Height) : GetHeights();
            foreach (float shift in Shifts.Where(s => start + s >= low - 0.25f && start + s <= high + 0.25f)) {
                Vector3 joint = main.GetPoint(start + shift);
                foreach (Vector3[] way in GetWays(from, new Vector3(joint.x, drop, joint.z), heights)) {
                    yield return Clean(way.Append(joint));
                }

                // Стояк в стене спускается в ней же и выходит уже на высоте трубы
                foreach (float height in main.IsOnWall || main.Height < LowestAbove ? NoDetours : heights) {
                    yield return Clean(new[] { from, new Vector3(from.x, from.y, height), new Vector3(joint.x, from.y, height), new Vector3(joint.x, from.y, joint.z), joint });
                }
            }
        }

        private IEnumerable<Vector3[]> GetWaysToBranch(BasementPipe branch, Vector3 from) {
            for (int i = 1; i < branch.Way.Length; i++) {
                Vector3 a = branch.Way[i - 1], b = branch.Way[i];
                if (a.y != b.y && a.z >= LowestAbove && Mathf.Abs(a.x - from.x) <= MaxToBranch && from.y >= Mathf.Min(a.y, b.y) && from.y <= Mathf.Max(a.y, b.y)) {
                    yield return Clean(new[] { from, new Vector3(from.x, from.y, a.z), new Vector3(a.x, from.y, a.z) });
                    // Стояк стоит в стене вдоль дома: сначала выйти из неё
                    foreach (float across in (_isDetouring ? Detours : NoDetours).Select(s => from.y + s).Where(y => y >= Mathf.Min(a.y, b.y) && y <= Mathf.Max(a.y, b.y))) {
                        yield return Clean(new[] { from, new Vector3(from.x, from.y, a.z), new Vector3(from.x, across, a.z), new Vector3(a.x, across, a.z) });
                    }
                }
            }
        }

        private static IEnumerable<float> GetHeights() => Enumerable.Range(0, Heights).Select(i => LowestAbove + i * HeightStep);

        // Подняться или опуститься до высоты, на ней один поворот, и к цели
        private IEnumerable<Vector3[]> GetWays(Vector3 from, Vector3 to, IEnumerable<float> heights) {
            foreach (float height in heights) {
                Vector3 up = new(from.x, from.y, height), down = new(to.x, to.y, height);
                yield return Clean(new[] { from, up, new Vector3(from.x, to.y, height), down, to });
                if (from.x != to.x && from.y != to.y) {
                    yield return Clean(new[] { from, up, new Vector3(to.x, from.y, height), down, to });
                }

                // В обход соседа, который стоит на том же прямом пути
                foreach (float shift in _isDetouring ? Detours : NoDetours) {
                    yield return Clean(new[] { from, up, new Vector3(from.x + shift, from.y, height), new Vector3(from.x + shift, to.y, height), down, to });
                    yield return Clean(new[] { from, up, new Vector3(from.x, from.y + shift, height), new Vector3(to.x, from.y + shift, height), down, to });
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
