using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Ведёт трубы подвала: под потолком выше головы, прямыми кусками, мимо всего, что уже занято
    public class BasementRouter {
        // Ниже этих высот труба над проходом не висит
        public const float LowestAbove = 4.1875f;
        private const float HeightStep = 0.25f;
        private const int Heights = 7;
        private const float DoorHeight = 4f;

        // Столько стояка у потолка занято, пока его не подключили
        private const float RiserLength = 0.75f;

        // Спуск перед трубами на стене прохода: половина самой толстой из них
        private const float ToWallPipes = 6f / 32f;

        // Дальше к чужой ветке не сворачивают
        private const float MaxToBranch = 5f;

        private static readonly float[] Shifts = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f, 1f, -1f, 1.5f, -1.5f, 2f, -2f, 3f, -3f };

        private static readonly float[] FarShifts = { 3.5f, -3.5f, 4f, -4f, 5f, -5f, 6f, -6f };

        private static readonly float[] Detours = { 0.5f, -0.5f, 1f, -1f, 1.5f, -1.5f, 2f, -2f }, NoDetours = { }, Around = { 0.5f, -0.5f, 1f, -1f, 1.5f, -1.5f, 2.5f, -2.5f };

        // Столько точек готовой трубы, по клетке между ними, пробует перемычка
        private const int JointsOnPipe = 5;

        // Высоты, на которых пробуют трубу
        private static readonly float[] AllHeights = Enumerable.Range(0, Heights).Select(i => LowestAbove + i * HeightStep).ToArray();

        private readonly BasementSpace _space;
        private readonly BasementWays _ways;
        private readonly RectInt _mains;

        // Вдоль и поперёк
        private readonly Vector2Int _size;
        private readonly HashSet<Vector2Int> _wallCells;
        private readonly BasementAxes _axes;
        private readonly List<BasementPipe> _pipes = new();
        private readonly List<Route> _routes = new();

        // Места оборудования с патрубками, в клетках дома
        private readonly List<Rect> _devices = new();
        private readonly Dictionary<Vector3, BasementPipe> _risers = new();

        // Стояк этажа — место, где он выходит из потолка подвала
        private readonly Dictionary<Vector3, Vector3> _drops = new();

        // Отсюда уже пробовали, и дороги не нашлось
        private readonly HashSet<Vector3> _tried = new();

        // Какие пути сейчас нужны
        private Search _search;

        // Всё сразу или по очереди: места рядом, дальние, обходы. Очередной поиск не повторяет пути прошлого
        private enum Search {
            All,
            Near,
            Far,
            Detours
        }

        private bool IsDetouring => _search is Search.All or Search.Detours;

        // Прямые пути, которым всё равно, далеко ли место
        private bool IsStraight => _search is Search.All or Search.Near;

        // Проложенная труба и все пути, которыми она могла бы пройти
        private class Route {
            public BasementPipe Pipe, Source, Joined;
            public Action AddWays;

            // Опустить стояк в другом месте, откуда дорога до магистралей прямая
            public Action MoveStart;
        }

        public BasementRouter(HousePlan basement, BasementAxes axes) {
            _axes = axes;
            _space = new BasementSpace(axes.IsUpright);
            _mains = basement.Mains;
            _wallCells = basement.Walls.ToHashSet();
            _size = axes.IsUpright ? new Vector2Int(basement.Size.y, basement.Size.x) : basement.Size;
            _ways = new BasementWays(_size);
            // Над лестницей проём в потолке, а в шахте лифта трубам делать нечего
            foreach (StairsPlan stairs in basement.Stairs) {
                AddObstacle(stairs.Area, Storeys.Height);
            }

            // Шахта занята вместе со стенами. На экране её видно сверху, как пол
            foreach (RectInt room in basement.Rooms.Where(r => r.Type == RoomType.LiftShaft).Select(r => r.Bounds)) {
                RectInt shaft = new(room.position - Vector2Int.one, room.size + Vector2Int.one * 2);
                AddObstacle(shaft, Storeys.Height);
                _space.AddView(new Rect(shaft.xMin - 0.5f, shaft.yMin - 0.5f, shaft.width, shaft.height), shaft.yMax - 0.5f, false);
            }

            foreach (StairsPlan stairs in basement.Stairs) {
                AddFlight(stairs);
            }

            foreach (PassagePlan passage in basement.Passages) {
                AddObstacle(passage.Area, DoorHeight);
                // Дверь видно только в стене поперёк взгляда
                if (passage.HasDoor && passage.Area.width > passage.Area.height) {
                    AddView(passage.Area, 0f, DoorHeight);
                }
            }

            foreach (Vector2Int cell in basement.Walls.Concat(basement.Passages.SelectMany(p => p.Area.GetCells()))) {
                _space.AddWall(axes.IsUpright ? new Vector2Int(cell.y, cell.x) : cell);
            }

            foreach (FurniturePlan item in basement.Furniture.Where(f => !FurnitureShapes.IsFlat(f.Type))) {
                AddObstacle(item.Footprint, BasementDevice.GetTop(item));
                if (item.Type == FurnitureType.TelecomRack) {
                    const float above = 0.35f;
                    _space.AddRoof(new Rect(item.Footprint.xMin - 0.5f, item.Footprint.yMin - 0.5f + BasementDevice.GetRoof(item), item.Footprint.width, above));
                }

                if (BasementDevice.HasFlanges(item)) {
                    AddView(item.Footprint, 0f, BasementDevice.GetDrawnTop(item), true);
                    foreach (Vector3 flange in BasementDevice.GetPipeFlanges(item)) {
                        _space.AddFlange(_axes.ToAxes(flange), item.Type == FurnitureType.HeatSubstation ? NetworkKind.Heat : NetworkKind.ColdWater);
                    }

                    _devices.Add(new Rect(item.Footprint.xMin - 0.5f, item.Footprint.yMin - 0.5f, item.Footprint.width, item.Footprint.height));
                }
            }
        }

        private void AddObstacle(RectInt area, float height) {
            (Vector3 min, Vector3 max) = GetBox(area, 0f, height);
            _space.AddObstacle(min, max);
        }

        private void AddView(RectInt area, float from, float to, bool isDevice = false) {
            // Рисунок стоит на лице стены или на переднем крае своего места
            float face = area.yMin - 0.5f;
            _space.AddView(new Rect(area.xMin - 0.5f, face + from, area.width, to - from), face, isDevice);
        }

        // Прямой марш на экране лежит наискось: по столбику на каждую клетку
        private void AddFlight(StairsPlan stairs) {
            const float height = 3.4f, railing = 1.6f;
            RectInt area = stairs.Area;
            if (stairs.IsDouble) {
                // Площадка на половине этажа, над ней перила
                _space.AddView(new Rect(area.xMin - 0.5f, area.yMin - 0.5f, area.width, area.height + Storeys.Height / 2f + railing), area.yMin - 0.5f, false);
                return;
            }

            for (int i = 0; i < area.width; i++) {
                float step = Storeys.Height * (stairs.IsRisingRight ? i : area.width - 1 - i) / area.width;
                _space.AddView(new Rect(area.xMin + i - 0.5f, area.yMin - 0.5f + step, 1f, height), area.yMin - 0.5f, false);
            }
        }

        private (Vector3, Vector3) GetBox(RectInt area, float from, float to) {
            Vector3 a = _axes.ToAxes(new Vector3(area.xMin - 0.5f, area.yMin - 0.5f, from)), b = _axes.ToAxes(new Vector3(area.xMax - 0.5f, area.yMax - 0.5f, to));
            return (Vector3.Min(a, b), Vector3.Max(a, b));
        }

        // Место под магистраль занято сразу по всей длине: ветки обойдут её, даже пока она не проложена
        public void Reserve(BasementMain main, float from, float to) {
            main.Place = (from, to);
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
            Vector3 top = start.Point;
            bool isRiser = start.End == PipeEnd.Ceiling && _drops.ContainsKey(top);
            if (isRiser) {
                MoveRiser(top, false, main);
            }

            start = isRiser ? new PipeStart(GetDrop(top), PipeEnd.Ceiling) : start;
            BasementPipe pipe = Create(main, thickness, start.End);
            main.Branches.Add(pipe);
            float radius = BasementSpace.GetRadius(pipe.Kind, thickness);
            Lay(new Route { Pipe = pipe, AddWays = AddWays, MoveStart = isRiser ? MoveStart : null }, start.Point);
            return pipe;

            void AddWays() {
                _ways.SetEnds(start.Wall, start.End == PipeEnd.Device, false);
                AddWaysToMain(main, start.Point, radius);
                _ways.SetEnds(start.Wall, false, false);
                foreach (BasementPipe branch in main.Branches) {
                    if (branch != pipe && branch.Way != null && branch.Start != PipeEnd.Joint) {
                        AddWaysToBranch(branch, start.Point);
                    }
                }
            }

            void MoveStart() {
                PutRiser(new BasementPipe { Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = thickness }, top, start.Point);
                _tried.Add(start.Point);
                MoveRiser(top, true, main);
                start = new PipeStart(GetDrop(top), PipeEnd.Ceiling);
                TakeRiser(start.Point);
            }
        }

        // Перемычка между двумя магистралями. near — где вдоль дома ей лучше встать
        public void AddBridge(BasementMain from, BasementMain to, float near, PipeThickness thickness) {
            BasementPipe pipe = Create(to, thickness, PipeEnd.Joint);
            from.Branches.Add(pipe);
            to.Branches.Add(pipe);
            float radius = BasementSpace.GetRadius(pipe.Kind, thickness);
            List<float> places = Enumerable.Range(0, 24).Select(i => near + (i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * 0.5f).Where(p => p >= from.Place.From && p <= from.Place.To).DefaultIfEmpty(from.Place.From).ToList();
            Lay(new Route { Pipe = pipe, Source = from.Pipe, AddWays = () => places.ForEach(p => AddWaysToMain(to, from.GetPoint(p), radius, true)) }, from.GetPoint(near));
        }

        // Перемычка к готовой трубе: к её первому повороту или чуть дальше
        public void AddBridge(BasementMain from, BasementPipe to, PipeThickness thickness) {
            BasementPipe pipe = Create(from, thickness, PipeEnd.Joint);
            from.Branches.Add(pipe);
            Vector3 start = to.Way[1], along = to.Way.Length > 2 ? to.Way[2] - start : Vector3.zero;
            List<Vector3> joints = Enumerable.Range(0, JointsOnPipe).Where(i => i <= along.magnitude).Select(i => start + along.normalized * i).ToList();
            List<float> places = Shifts.Concat(FarShifts).Select(s => start.x + s).Where(p => p >= from.Place.From && p <= from.Place.To).DefaultIfEmpty(from.Place.From).ToList();
            Lay(new Route { Pipe = pipe, Source = from.Pipe, AddWays = () => joints.ForEach(j => AddWaysTo(j)) }, from.GetPoint(start.x));

            void AddWaysTo(Vector3 joint) {
                float[] heights = AllHeights.Append(joint.z).Append(from.Height).ToArray();
                if (IsStraight) {
                    places.ForEach(p => AddWays(to, from.GetPoint(p), joint, heights, true, false));
                }
            }
        }

        // От ввода к патрубку или к щиту первого этажа
        public void Connect(NetworkKind kind, bool isReturn, PipeThickness thickness, PipeStart start, Vector3 to, PipeEnd end = PipeEnd.Device) {
            BasementPipe pipe = new() { Kind = kind, IsReturn = isReturn, Thickness = thickness, Start = start.End, End = end };
            TakeRiser(to);
            Lay(new Route { Pipe = pipe, AddWays = AddAll }, start.Point);

            void AddAll() {
                _ways.SetEnds(start.Wall, false, end == PipeEnd.Device);
                AddWays(null, start.Point, to, AllHeights, IsStraight, IsDetouring);
                if (IsDetouring) {
                    AddWaysAround(start.Point, to);
                }
            }
        }

        // Здесь будет стояк: у потолка мимо него обойдут и те, кто ляжет раньше
        public void ReserveRiser(NetworkKind kind, bool isReturn, PipeThickness thickness, Vector3 top) {
            if (!_drops.ContainsKey(top)) {
                PutRiser(new BasementPipe { Kind = kind, IsReturn = isReturn, Thickness = thickness }, top, top);
            }
        }

        // Известны все стояки: те, что над маршем и перед дверью, проходят в перекрытии до свободного места сбоку
        public void MoveRisers() => _drops.Keys.ToList().ForEach(t => MoveRiser(t, false));

        // isStraight — ему идти до магистралей одному: заодно обойдёт в перекрытии двери и приборы на этом пути
        // main — к ней он подключится: от короткой магистрали ряда не уходит
        public void MoveRiser(Vector3 top, bool isStraight, BasementMain main = null) {
            const float step = 0.25f, inSlab = 0.25f;
            const int steps = 40;
            Vector3 old = _drops[top], down = Vector3.back * RiserLength;
            // В тесноте два стояка вышли в одной точке, и второй уже забрали
            if (!_risers.TryGetValue(old, out BasementPipe pipe)) {
                return;
            }

            bool isSewer = pipe.Kind == NetworkKind.Sewer;
            float radius = BasementSpace.GetRadius(pipe.Kind, pipe.Thickness), wall = _axes.GetAcross(0);
            bool IsAlongMain(Vector3 place) => main == null || place.x >= main.Place.From - step && place.x <= main.Place.To + step;
            bool isAlongMain = IsAlongMain(old);
            // Лучше там, откуда и до магистралей прямая дорога
            float GetHidden(Vector3 place) => _space.CountHidden(place + down, new Vector3(place.x, wall, place.z - RiserLength), radius);
            // И не прямо над прибором: там подводки к нему
            bool IsBad(Vector3 place) => _space.IsForbidden(place, place + down, radius) || _devices.Any(d => d.Contains((Vector2)_axes.ToAxes(place))) || isSewer && IsOnSideWall(_axes.ToAxes(place));
            // И не там, где на экране уже идёт чужая труба
            bool IsOnPipes(Vector3 place) => _space.IsOnPipes(pipe, place, place + down);
            if (!_tried.Contains(old) && !IsBad(old) && !IsOnPipes(old) && (!isStraight || GetHidden(old) == 0f)) {
                return;
            }

            _space.Remove(pipe);
            _risers.Remove(old);
            // Сбоку на экране
            Vector3 aside = _axes.ToAxes(Vector3.right) * step;
            Vector3 drop = Enumerable.Range(1, steps * 2).Select(i => top + aside * ((i + 1) / 2 * (i % 2 == 0 ? 1 : -1)))
                .Where(p => IsInside(p) && (!isAlongMain || IsAlongMain(p)) && !IsBad(p) && !_tried.Contains(p) && !_space.IsInSideWall(p, _axes.ToAxes(Vector3.up)) && _drops.All(d => d.Key == top || (d.Key - p).magnitude > step && (d.Value - p).magnitude > step) && _space.GetHits(pipe, new[] { p, p + down }).Count == 0)
                .OrderBy(IsOnPipes).ThenBy(GetHidden).ThenBy(p => _space.GetHits(pipe, new[] { p + down, new Vector3(p.x, wall, p.z - RiserLength) }).Count).DefaultIfEmpty(old).First();
            PutRiser(pipe, top, drop);
            _pipes.RemoveAll(p => p.IsBuried && p.Way[0] == top);
            if (drop != top) {
                Vector3 up = Vector3.forward * inSlab;
                _pipes.Add(new BasementPipe { Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = pipe.Thickness, Way = new[] { top, top + up, drop + up, drop }, Start = PipeEnd.Ceiling, End = PipeEnd.Ceiling, IsBuried = true });
            }
        }

        // Толстый стояк с фланцем в боковой стене или на экране поверх её среза: рисовать его там негде
        private bool IsOnSideWall(Vector3 place) {
            const float flange = 0.4f;
            foreach (float x in new[] { place.x - flange, place.x + flange }) {
                Vector2Int cell = Vector2Int.RoundToInt(new Vector2(x, place.y));
                if (IsSideWall(cell) || IsSideWall(cell + Vector2Int.up) || IsSideWall(cell + Vector2Int.down) || IsSideWall(Vector2Int.RoundToInt(new Vector2(x, place.y + place.z)))) {
                    return true;
                }
            }

            return false;
        }

        // В клетках дома
        private bool IsSideWall(Vector2Int cell) => _wallCells.Contains(cell) && !_wallCells.Contains(cell + Vector2Int.left) && !_wallCells.Contains(cell + Vector2Int.right);

        private void TakeRiser(Vector3 drop) {
            if (_risers.Remove(drop, out BasementPipe riser)) {
                _space.Remove(riser);
            }
        }

        private void PutRiser(BasementPipe pipe, Vector3 top, Vector3 drop) {
            _drops[top] = drop;
            _risers[drop] = pipe;
            _space.Add(pipe, new[] { drop, drop + Vector3.back * RiserLength });
        }

        // Где стояк на самом деле выходит из потолка
        public Vector3 GetDrop(Vector3 top) => _drops.GetValueOrDefault(top, top);

        public void AddOutlet(Vector3 point) => _space.AddOutlet(point);

        // Здесь пройдёт труба, которую проложат последней
        public void Block(BasementPipe pipe) => _space.Add(pipe, pipe.Way);

        // Готовый путь
        public void Add(BasementPipe pipe) {
            _pipes.Add(pipe);
            _space.Add(pipe, pipe.Way);
        }

        public void Remove(BasementPipe pipe) {
            _pipes.Remove(pipe);
            _space.Remove(pipe);
        }

        // Не упрётся ли ввод в проём или оборудование
        public bool IsFree(Vector3 from, Vector3 to) => _space.GetHits(new BasementPipe { Kind = NetworkKind.Heat, Thickness = PipeThickness.Big }, new[] { from, to }).Count == 0;

        // Сколько ступеней марша, дверей и приборов загородит прямая труба
        public float CountHidden(Vector3 from, Vector3 to) {
            const float radius = 0.2f;
            return _space.CountHidden(from, to, radius);
        }

        public bool IsForbidden(Vector3 from, Vector3 to) => _space.IsForbidden(from, to, BasementSpace.GetRadius(NetworkKind.Heat, PipeThickness.Middle));

        public bool IsBehindPipes(Rect area, float depth) => _space.IsBehindPipes(area, depth);

        // Ещё раз разводит те, что всё-таки столкнулись: теперь известны все
        public void Settle() {
            const int rounds = 3;
            Untangle(rounds);
            // Так и не обошёл дверь или соседа: пусть выйдет из потолка в другом месте, а не вышло там — в следующем
            for (int i = 0; i < rounds; i++) {
                List<Route> bad = _routes.Where(r => r.MoveStart != null && GetHits(r).Count > 0).ToList();
                if (bad.Count == 0) {
                    return;
                }

                foreach (Route route in bad) {
                    List<Route> branches = _routes.Where(r => r.Joined == route.Pipe).ToList();
                    branches.Prepend(route).ToList().ForEach(r => _space.Remove(r.Pipe));
                    route.MoveStart();
                    branches.Prepend(route).ToList().ForEach(r => Pick(r));
                }

                Untangle(1);
            }
        }

        private void Untangle(int rounds) {
            for (int i = 0; i < rounds; i++) {
                List<Route> bad = _routes.Where(r => GetHits(r).Count > 0).ToList();
                if (bad.Count == 0) {
                    return;
                }

                bad.ForEach(Untangle);
            }
        }

        private void Lay(Route route, Vector3 start) {
            TakeRiser(start);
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
            const float near = 1.5f;
            List<Route> others = _routes.Where(r => r != route && hits.Contains(r.Pipe)).ToList();
            // Мешает магистраль, её не сдвинуть: подвинется сосед, который занял обход
            others = others.Count > 0 ? others : _routes.Where(r => r != route && (r.Pipe.Way[0] - route.Pipe.Way[0]).magnitude < near).ToList();
            List<Route> all = others.Prepend(route).ToList();
            // Из всех перестановок остаётся та, что дешевле всего вышла
            float bestGain = 0f;
            Dictionary<Route, (Vector3[] Way, BasementPipe Joined)> best = new();
            foreach (List<Route> moved in others.SelectMany(o => new[] { new List<Route> { route, o }, new List<Route> { o, route } }).Append(all)) {
                if (moved.Any(HasBranches)) {
                    continue;
                }

                Dictionary<Route, (Vector3[] Way, BasementPipe Joined)> old = moved.ToDictionary(r => r, r => (r.Pipe.Way, r.Joined));
                float before = moved.Sum(GetCost);
                moved.ForEach(r => _space.Remove(r.Pipe));
                moved.ForEach(r => Pick(r, true));
                float after = moved.Sum(GetCost), gain = before - after;
                if (gain > bestGain) {
                    bestGain = gain;
                    best = moved.ToDictionary(r => r, r => (r.Pipe.Way, r.Joined));
                }

                Move(old);
                if (after - best.Values.Sum(w => BasementWays.GetLength(w.Way)) < BasementSpace.BadCost) {
                    break;
                }
            }

            Move(best);
        }

        private void Move(Dictionary<Route, (Vector3[] Way, BasementPipe Joined)> ways) {
            foreach ((Route route, (Vector3[] way, BasementPipe joined)) in ways) {
                _space.Remove(route.Pipe);
                (route.Pipe.Way, route.Joined) = (way, joined);
                _space.Add(route.Pipe, way);
            }
        }

        private float GetCost(Route route) {
            Vector3[] way = route.Pipe.Way;
            _space.Focus(route.Pipe, way.Min(p => p.x), way.Max(p => p.x));
            return BasementWays.GetLength(way) + _space.GetCost(route.Pipe, way, route.Joined, route.Source, float.MaxValue);
        }

        private bool HasBranches(Route route) => _routes.Any(r => r.Joined == route.Pipe);

        private List<BasementPipe> GetHits(Route route) => _space.GetHits(route.Pipe, route.Pipe.Way);

        public IReadOnlyList<BasementPipe> Pipes => _pipes;

        private static BasementPipe Create(BasementMain main, PipeThickness thickness, PipeEnd start) => new() { Kind = main.Pipe.Kind, IsReturn = main.Pipe.IsReturn, Thickness = thickness, Start = start, End = PipeEnd.Joint };

        // Самый короткий путь, на котором никого не задеть
        private void Pick(Route route, bool isUntangling = false) {
            // Почти всегда хватает и близкого места: дальние перебираем, только если там тесно
            const float good = 7f;
            _search = isUntangling ? Search.All : Search.Near;
            _ways.Start();
            float cost = Find(route, float.MaxValue);
            if (!isUntangling && cost - BasementWays.GetLength(route.Pipe.Way) > good) {
                _search = Search.Far;
                cost = Find(route, cost);
            }

            if (!isUntangling && cost - BasementWays.GetLength(route.Pipe.Way) >= BasementSpace.BadCost) {
                _search = Search.Detours;
                Find(route, cost);
            }

            _space.Add(route.Pipe, route.Pipe.Way);
        }

        // Дороже bestCost не нужен. Возвращает, во что обошёлся найденный
        private float Find(Route route, float bestCost) {
            _ways.Clear(bestCost);
            route.AddWays();
            int count = _ways.Sort();
            if (count == 0) {
                return bestCost;
            }

            (float from, float to) = _ways.GetSpan();
            _space.Focus(route.Pipe, from, to);
            int best = -1;
            for (int i = 0; i < count; i++) {
                BasementWays.Way way = _ways.Get(i);
                if (way.Length >= bestCost) {
                    break;
                }

                float cost = way.Length + _space.GetCost(route.Pipe, _ways.GetPoints(way), way.Target, route.Source, bestCost - way.Length);
                if (cost < bestCost) {
                    (best, bestCost) = (i, cost);
                }
            }

            if (best >= 0) {
                (route.Pipe.Way, route.Joined) = (_ways.GetPoints(_ways.Get(best)).ToArray(), _ways.Get(best).Target);
            }

            return bestCost;
        }

        public bool IsInside(Vector3 point) => BasementWays.IsInside(point, _size);

        private void AddWaysToMain(BasementMain main, Vector3 from, float radius, bool isBridge = false) {
            float low = Mathf.Max(_axes.GetAlong(_mains.min), main.Place.From), high = Mathf.Min(_axes.GetAlong(_mains.max - Vector2Int.one), main.Place.To);
            // Стояк в торцевой стене: магистраль до неё не доходит
            float start = Mathf.Clamp(from.x, low, high), drop = !main.IsOnWall ? main.Across : _axes.IsInPipeWall(from.y) ? from.y : main.Across + _axes.Inward * (radius + ToWallPipes);
            float[] heights = main.Height >= LowestAbove ? AllHeights.Append(main.Height).ToArray() : AllHeights;
            // Далеко в сторону ещё и с обходом не пробуем: таких путей тысячи
            const float maxDetourShift = 1f, gap = 0.25f;
            // Перемычке хватает того, что она может встать в другом месте
            const int near = 5;
            (int first, int last) = _search switch {
                Search.Near => (0, isBridge ? 1 : near),
                Search.Far => (near, isBridge ? near : Shifts.Length),
                Search.Detours => (isBridge ? 1 : 0, isBridge ? near : Shifts.Length),
                _ => (0, isBridge ? near : Shifts.Length)
            };
            bool isStraight = isBridge || _search != Search.Detours;
            foreach (float shift in Shifts.AsSpan(first, last - first)) {
                if (start + shift < low - gap || start + shift > high + gap) {
                    continue;
                }

                Vector3 joint = main.GetPoint(start + shift);
                AddWays(main.Pipe, from, new Vector3(joint.x, drop, joint.z), heights, isStraight, IsDetouring && !isBridge && Mathf.Abs(shift) <= maxDetourShift, joint);
                // Стояк в стене спускается в ней же и выходит уже на высоте трубы
                foreach (float height in !isStraight || main.IsOnWall || main.Height < LowestAbove ? NoDetours : heights) {
                    _ways.Add(main.Pipe, stackalloc[] { from, new Vector3(from.x, from.y, height), new Vector3(joint.x, from.y, height), new Vector3(joint.x, from.y, joint.z), joint });
                }
            }
        }

        private void AddWaysToBranch(BasementPipe branch, Vector3 from) {
            for (int i = 1; i < branch.Way.Length; i++) {
                Vector3 a = branch.Way[i - 1], b = branch.Way[i];
                float low = Mathf.Min(a.y, b.y), high = Mathf.Max(a.y, b.y);
                if (a.y != b.y && a.z >= LowestAbove && Mathf.Abs(a.x - from.x) <= MaxToBranch && from.y >= low && from.y <= high) {
                    if (IsStraight) {
                        _ways.Add(branch, stackalloc[] { from, new Vector3(from.x, from.y, a.z), new Vector3(a.x, from.y, a.z) });
                    }

                    // Стояк стоит в стене вдоль дома: сначала выйти из неё
                    foreach (float shift in IsDetouring ? Detours : NoDetours) {
                        float across = from.y + shift;
                        if (across >= low && across <= high) {
                            _ways.Add(branch, stackalloc[] { from, new Vector3(from.x, from.y, a.z), new Vector3(from.x, across, a.z), new Vector3(a.x, across, a.z) });
                        }
                    }
                }
            }
        }

        // Подняться или опуститься до высоты, на ней один поворот, и к цели. joint — если от неё ещё кусок до самой трубы
        private void AddWays(BasementPipe target, Vector3 from, Vector3 to, float[] heights, bool isStraight, bool isDetouring, Vector3? joint = null) {
            for (int i = 0; i < heights.Length; i++) {
                float height = heights[i];
                Vector3 up = new(from.x, from.y, height), down = new(to.x, to.y, height);
                if (isStraight) {
                    _ways.Add(target, stackalloc[] { from, up, new Vector3(from.x, to.y, height), down, to }, joint);
                }

                if (isStraight && from.x != to.x && from.y != to.y) {
                    _ways.Add(target, stackalloc[] { from, up, new Vector3(to.x, from.y, height), down, to }, joint);
                }

                // В обход соседа, который стоит на том же прямом пути. Хватит каждой второй высоты
                foreach (float shift in isDetouring && i % 2 == 0 ? Detours : NoDetours) {
                    _ways.Add(target, stackalloc[] { from, up, new Vector3(from.x + shift, from.y, height), new Vector3(from.x + shift, to.y, height), down, to }, joint);
                    _ways.Add(target, stackalloc[] { from, up, new Vector3(from.x, from.y + shift, height), new Vector3(to.x, from.y + shift, height), down, to }, joint);
                }
            }
        }

        // К прибору сбоку: последний поворот не над ним самим, а рядом
        private void AddWaysAround(Vector3 from, Vector3 to) {
            foreach (float height in AllHeights) {
                Vector3 up = new(from.x, from.y, height), down = new(to.x, to.y, height);
                foreach (float shift in Around) {
                    _ways.Add(null, stackalloc[] { from, up, new Vector3(from.x, to.y + shift, height), new Vector3(to.x, to.y + shift, height), down, to });
                    _ways.Add(null, stackalloc[] { from, up, new Vector3(to.x + shift, from.y, height), new Vector3(to.x + shift, to.y, height), down, to });
                    // Над рядом стояков и сразу вниз, под трубы у самого прибора
                    if (height > LowestAbove) {
                        Vector3 over = new(to.x, to.y + shift, height);
                        _ways.Add(null, stackalloc[] { from, up, new Vector3(from.x, over.y, height), over, new Vector3(over.x, over.y, LowestAbove), new Vector3(to.x, to.y, LowestAbove), to });
                    }
                }
            }
        }

        // Без точек, в которых труба не поворачивает
        public static Vector3[] Clean(IEnumerable<Vector3> points) {
            Vector3[] way = points.ToArray();
            return way.AsSpan(0, BasementWays.Clean(way)).ToArray();
        }
    }
}
