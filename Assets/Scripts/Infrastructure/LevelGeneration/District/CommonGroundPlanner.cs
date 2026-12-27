using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Ничья земля вокруг домов с подъездами: палисадники, огороды, тропинки напрямик, вытоптанное и машины где придётся
    public class CommonGroundPlanner {
        private const int CarWidth = 9, CarDepth = 3, CarColors = 5;
        private static readonly FurnitureType[] Cars = { FurnitureType.CarSedan, FurnitureType.CarHatchback };

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly List<PlacedHouse> _houses;

        // Главные тропы, от них отходят остальные
        private readonly List<List<Vector2>> _mainTrails = new();

        public CommonGroundPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
            _houses = plan.Houses.Where(h => h.Plan.IsApartments).ToList();
        }

        public void PlanAll() {
            WearVerges();
            WearNearSheds();
            foreach (PlacedHouse house in _houses.Where(h => h.Plan.IsLowRise)) {
                AddApron(house);
            }

            foreach (PlacedHouse house in _houses) {
                AddMainTrail(house);
            }

            // Из большого дома расходятся в разные стороны
            foreach (PlacedHouse house in _houses.Where(h => GetDoorsteps(h).Count() > 1)) {
                AddMainTrail(house);
            }

            foreach (PlacedHouse house in _houses) {
                AddBranches(house);
                AddShortcuts(house);
            }

            foreach (PlacedHouse house in _houses) {
                AddGardens(house);
                AddLooseCars(house);
                AddClothesline(house);
                WearYard(house);
            }

            foreach (PlacedHouse house in _houses) {
                AddJunk(house);
            }

            AddTyres();

            ParkAlongStreets();
            RemoveDoubles();
            RemoveScraps();
        }

        // Если от крыльца уже идёт тропа через двор, короткая рядом с ней не нужна
        private void RemoveDoubles() {
            const float porch = 14f, beside = 6f;
            foreach (TrailLine trail in _plan.Trails.Where(t => CityCurve.GetLength(t.Points) < porch).ToList()) {
                TrailLine longer = _plan.Trails.FirstOrDefault(t => CityCurve.GetLength(t.Points) >= porch && Vector2.Distance(t.Points[0], trail.Points[0]) < beside + 1f && trail.Points.All(p => CityCurve.GetNearest(t.Points, p).distance < beside));
                if (longer != null) {
                    longer.Points.Insert(0, trail.Points[0]);
                    _plan.Trails.Remove(trail);
                }
            }
        }

        // Дорога и утоптанная площадка скрывают тропу. Короткие куски, которые торчат из-под них, выглядят пятнами
        private void RemoveScraps() {
            const float shortest = 8f, porch = 20f;
            const int under = 4;
            List<WornGround> trodden = _plan.Worn.Where(w => w.IsTrodden).ToList();
            foreach (TrailLine trail in _plan.Trails.ToList()) {
                List<Vector2> way = Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(trail.Points)) + 1).Select(i => CityCurve.GetPoint(trail.Points, i).point).ToList();
                bool isOnTrodden = way.Any(p => trodden.Any(w => w.GetDepth(p) > 0f));
                bool[] isHidden = way.Select(p => _plan.RoadCells.Contains(Vector2Int.RoundToInt(p)) || !_plan.Area.Contains(Vector2Int.RoundToInt(p)) || trodden.Any(w => w.GetDepth(p) > 0f)).ToArray();
                if (isHidden.All(h => !h) || !isOnTrodden && way.Count < porch) {
                    continue;
                }

                _plan.Trails.Remove(trail);
                for (int start = 0; start < way.Count; start++) {
                    if (isHidden[start]) {
                        continue;
                    }

                    int end = start;
                    while (end + 1 < way.Count && !isHidden[end + 1]) {
                        end++;
                    }

                    if (end - start >= shortest) {
                        int from = Mathf.Max(0, start - under), to = Mathf.Min(way.Count - 1, end + under);
                        _plan.AddTrail(way.GetRange(from, to - from + 1), trail.HalfWidth);
                    }

                    start = end;
                }
            }
        }

        // На обочины съезжают и ставят колёса: трава у проездов и улиц без тротуара вытоптана
        private void WearVerges() {
            const float verge = 4.5f;
            foreach (RoadLine road in _plan.Roads.Where(r => !r.HasSidewalks && _houses.Any(h => CityCurve.GetNearest(r.Points, h.Area.center).distance < 80f))) {
                for (int i = 1; i < road.Points.Count; i++) {
                    _plan.AddWorn(road.Points[i - 1], road.Points[i], road.Width / 2f + verge, isBehindHedge: true);
                }
            }
        }

        // У дверей сараев и у остановок трава не растёт
        private void WearNearSheds() {
            const int distance = 2;
            const float width = 4.5f;
            foreach (RectInt area in _plan.Houses.Where(h => h.Plan.IsUtility).Select(h => h.Area)) {
                _plan.AddWorn(new Vector2(area.xMin + 1, area.yMin - distance), new Vector2(area.xMax - 2, area.yMin - distance), width);
            }

            foreach (RectInt area in _plan.Pavilions.Select(p => p.Footprint)) {
                _plan.AddWorn(new Vector2(area.xMin, area.yMin - 1), new Vector2(area.xMax, area.yMin - 1), width);
            }
        }

        // У малоэтажек перед подъездами голая земля во всю длину дома до самого проезда
        private void AddApron(PlacedHouse house) {
            const float radius = 8.5f, distance = 6f, inset = 5f;
            RectInt area = house.Area;
            if (!house.Plan.IsEndOn) {
                _plan.AddWorn(new Vector2(area.xMin + inset, area.yMin - distance), new Vector2(area.xMax - inset, area.yMin - distance), radius, true);
                return;
            }

            float x = house.Plan.Entrances == Side.West ? area.xMin - distance : area.xMax + distance;
            _plan.AddWorn(new Vector2(x, area.yMin + inset), new Vector2(x, area.yMax - inset), radius, true);
        }

        // Главная тропа дома: наискосок через двор к другому дому, магазину, остановке, прямо на улицу или к проходу между домами
        private void AddMainTrail(PlacedHouse house) {
            const float minLength = 30f, maxLength = 160f, minSlope = 0.25f, apart = 14f;
            List<Vector2> doors = GetDoorsteps(house).ToList();
            List<(Vector2 point, Vector2? exit)> targets = GetTargets(house).Concat(GetStreetEnds(house)).Select(t => (t, (Vector2?)null)).Concat(GetPassages(house).Select(p => (p.corner, (Vector2?)p.exit))).ToList();
            foreach ((Vector2 door, (Vector2 target, Vector2? exit)) in doors.SelectMany(d => targets.Select(t => (d, t))).Where(p => (p.d - p.t.point).magnitude is > minLength and < maxLength).OrderBy(p => (p.d - p.t.point).magnitude * _random.Range(0.6f, 1.4f))) {
                Vector2 way = (target - door).normalized, middle = (door + target) / 2f;
                bool isDiagonal = Mathf.Min(Mathf.Abs(way.x), Mathf.Abs(way.y)) > minSlope;
                if (!isDiagonal || _mainTrails.Any(m => CityCurve.GetNearest(m, middle).distance < apart) || FindWay(door, target) is not { } trail) {
                    continue;
                }

                if (exit is { } street) {
                    if (FindWay(target, street) is not { } passage) {
                        continue;
                    }

                    trail = Smooth(trail.Concat(passage.Skip(1)).ToList());
                }

                AddWay(trail, TrailLine.Wide);
                _mainTrails.Add(trail);
                return;
            }
        }

        // Угол срезают
        private static List<Vector2> Smooth(List<Vector2> points) {
            const int passes = 2;
            for (int pass = 0; pass < passes; pass++) {
                List<Vector2> line = points;
                points = Enumerable.Range(1, line.Count - 1).SelectMany(i => new[] { Vector2.Lerp(line[i - 1], line[i], 0.25f), Vector2.Lerp(line[i - 1], line[i], 0.75f) }).Prepend(line[0]).Append(line[^1]).ToList();
            }

            return points;
        }

        // Мимо торца соседнего дома, от дальнего угла до дороги перед ним
        private IEnumerable<(Vector2 corner, Vector2 exit)> GetPassages(PlacedHouse house) {
            const int aside = 6, behind = 3, reach = 34;
            foreach (PlacedHouse other in _houses.Where(h => h != house && !h.Plan.IsEndOn)) {
                foreach (int x in new[] { other.Area.xMin - aside, other.Area.xMax - 1 + aside }) {
                    foreach (int down in Enumerable.Range(2, reach).Where(d => _plan.RoadCells.Contains(new Vector2Int(x, other.Area.yMin - d))).Take(1)) {
                        yield return (new Vector2(x, other.Drawn.yMax + behind), new Vector2(x, other.Area.yMin - down));
                    }
                }
            }
        }

        // Остальные подъезды выходят на главную тропу, поэтому она ветвится
        private void AddBranches(PlacedHouse house) {
            const float minLength = 12f, maxLength = 60f, step = 4f;
            foreach (Vector2 door in GetDoorsteps(house)) {
                if (_mainTrails.Any(m => CityCurve.GetNearest(m, door).distance < minLength / 2f)) {
                    continue;
                }

                IEnumerable<Vector2> joints = _mainTrails.SelectMany(m => Enumerable.Range(1, Mathf.Max(0, Mathf.FloorToInt(CityCurve.GetLength(m) / step) - 1)).Select(i => CityCurve.GetPoint(m, i * step).point));
                // Вливается под острым углом, не под прямым: идут всё-таки дальше, а не к тропе
                foreach (Vector2 joint in joints.Where(j => (j - door).magnitude is > minLength and < maxLength).OrderBy(j => (j - door).magnitude * _random.Range(1f, 1.5f)).Take(12)) {
                    if (TryAddShortcut(door, joint, TrailLine.Narrow)) {
                        break;
                    }
                }
            }
        }

        // Между домами, магазинами, сараями и остановками ходят по прямой, а не по проездам
        private void AddShortcuts(PlacedHouse house) {
            const int minLength = 16, maxLength = 80;
            Vector2 start = _random.Pick(GetDoorsteps(house).ToList());
            foreach (Vector2 target in GetTargets(house).Concat(_plan.Playgrounds.Select(p => GetNearestEdge(p, start))).OrderBy(t => (t - start).sqrMagnitude)) {
                float length = Vector2.Distance(start, target);
                if (length > maxLength || length > minLength && TryAddShortcut(start, target, TrailLine.Narrow)) {
                    return;
                }
            }
        }

        private IEnumerable<Vector2> GetTargets(PlacedHouse house) {
            return _plan.Houses.Where(h => h != house && !h.Plan.IsPrivate && !h.Plan.IsPublic && h.Plan.Scheme != HouseScheme.Transformer).SelectMany(h => h.Plan.IsApartments ? GetDoorsteps(h) : GetDoorsteps(h).Take(1))
                .Concat(_plan.Pavilions.Select(p => new Vector2(p.Footprint.center.x, p.Footprint.yMin - 2)));
        }

        // Места, где со двора выходят на тротуар
        private IEnumerable<Vector2> GetStreetEnds(PlacedHouse house) {
            const float step = 9f, reach = 110f;
            foreach (RoadLine road in _plan.Roads.Where(r => r.IsStreet)) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = step; along < length; along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                    Vector2 toHouse = house.Area.center - point, aside = Vector2.Perpendicular(direction);
                    Vector2 end = point + aside * (Mathf.Sign(Vector2.Dot(aside, toHouse)) * (road.Reach - 1f));
                    if (toHouse.magnitude < reach && _plan.Area.Contains(Vector2Int.RoundToInt(end))) {
                        yield return end;
                    }
                }
            }
        }

        private static Vector2 GetNearestEdge(RectInt area, Vector2 point) => new(Mathf.Clamp(point.x, area.xMin, area.xMax - 1), Mathf.Clamp(point.y, area.yMin, area.yMax - 1));

        private static IEnumerable<Vector2> GetDoorsteps(PlacedHouse house) {
            const int distance = 5;
            return house.Plan.Passages.Where(p => p.IsEntrance).Select(p => new Vector2(house.Position.x + p.Area.xMin + p.Area.width / 2, house.Position.y + p.Area.yMin - distance));
        }

        private bool TryAddShortcut(Vector2 from, Vector2 to, float halfWidth) {
            if (FindWay(from, to) is not { } points) {
                return false;
            }

            AddWay(points, halfWidth);
            return true;
        }

        private void AddWay(List<Vector2> points, float halfWidth) {
            _plan.AddTrail(points, halfWidth);
            _plan.Paths.UnionWith(GetWayCells(points).Where(c => !_plan.RoadCells.Contains(c)));
        }

        private static HashSet<Vector2Int> GetWayCells(List<Vector2> points) {
            const float step = 0.5f;
            HashSet<Vector2Int> cells = new();
            float length = CityCurve.GetLength(points);
            for (float along = 0f; along <= length; along += step) {
                cells.UnionWith(new RectInt(Vector2Int.RoundToInt(CityCurve.GetPoint(points, along).point) - Vector2Int.one, Vector2Int.one * 3).GetCells());
            }

            return cells;
        }

        // Почти прямая, слегка в обход, если мешает угол или куст. null — пройти негде
        private List<Vector2> FindWay(Vector2 from, Vector2 to) {
            const int bends = 8;
            const float doorstep = 7f, maxOnRoad = 0.3f, beside = 4f, alongRoad = 7f, parallel = 0.85f, maxAlongRoad = 0.35f;
            Vector2 aside = Vector2.Perpendicular(to - from).normalized;
            List<RectInt> drawn = _houses.Select(h => new RectInt(h.Drawn.xMin - 1, h.Drawn.yMin, h.Drawn.width + 2, h.Drawn.height + 1)).ToList();
            foreach (float bend in new[] { 0.06f, -0.06f, 0.18f, -0.18f, 0.32f, -0.32f }) {
                Vector2 middle = (from + to) / 2f + aside * (bend * Vector2.Distance(from, to));
                List<Vector2> points = Enumerable.Range(0, bends + 1).Select(i => i / (float)bends).Select(t => Vector2.Lerp(Vector2.Lerp(from, middle, t), Vector2.Lerp(middle, to, t), t)).ToList();
                HashSet<Vector2Int> cells = GetWayCells(points);
                float length = CityCurve.GetLength(points);
                if (!cells.All(c => _plan.IsWalkable(c) && !_plan.Houses.Any(h => (h.Plan.IsPrivate || h.Plan.IsPublic) && h.Plot.Contains(c)))) {
                    continue;
                }

                // Тропа, уходящая под нарисованную крышу, выглядит путём сквозь дом
                if (cells.Any(c => Vector2.Distance(c, from) > doorstep && Vector2.Distance(c, to) > doorstep && drawn.Any(r => r.Contains(c)))) {
                    continue;
                }

                // Через улицу и по проезду тропу не топчут: от неё остались бы обрывки
                List<Vector2> way = Enumerable.Range(0, Mathf.CeilToInt(length)).Select(i => CityCurve.GetPoint(points, i).point).ToList();
                bool isAtEnd(Vector2 p) => Vector2.Distance(p, from) < doorstep || Vector2.Distance(p, to) < doorstep;
                if (way.Count(p => _plan.RoadCells.Contains(Vector2Int.RoundToInt(p))) > way.Count * maxOnRoad || way.Any(p => !isAtEnd(p) && _plan.Roads.Any(r => r.IsStreet && CityCurve.GetNearest(r.Points, p).distance < r.Reach)) ||
                    way.Any(p => Vector2.Distance(p, to) > 1.5f && _plan.Playgrounds.Any(area => area.Contains(Vector2Int.RoundToInt(p))))) {
                    continue;
                }

                // Вдоль дороги идут по самой дороге
                if (way.Count(p => !isAtEnd(p) && _plan.Roads.Any(r => IsAlong(r, p, (to - from).normalized, alongRoad, parallel))) > way.Count * maxAlongRoad) {
                    continue;
                }

                // Рядом с тропой другую такую же не протаптывают
                if (way.Count(p => !isAtEnd(p) && _plan.Trails.Any(t => CityCurve.GetNearest(t.Points, p).distance < beside)) > way.Count / 3) {
                    continue;
                }

                return points;
            }

            return null;
        }

        private static bool IsAlong(RoadLine road, Vector2 point, Vector2 way, float distance, float parallel) {
            (float aside, float along) = CityCurve.GetNearest(road.Points, point);
            return aside < road.Reach + distance && Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(road.Points, along).direction, way)) > parallel;
        }

        private void AddFenceRow(PlacedHouse house, int from, int to, int y) {
            const int minWidth = 2;
            int start = from;
            for (int x = from; x <= to; x++) {
                if (x < to && _plan.IsFree(new Vector2Int(x, y))) {
                    continue;
                }

                if (x - start >= minWidth) {
                    _plan.AddFence(new FencePlan { Area = new RectInt(start, y, x - start, 1), Owner = house });
                }

                start = x + 1;
            }
        }

        // Самозахваченные грядки: забор спереди и сзади, по бокам кусты
        private void AddGardens(PlacedHouse house) {
            const int attempts = 60, reach = 46, margin = 3, maxGardens = 7;
            for (int count = _random.Range(0, house.Plan.IsLowRise ? 2 : 1); count > 0 && _plan.Gardens.Count < maxGardens; count--) {
                Vector2Int size = new(_random.Range(13, 19), _random.Range(5, 6) * 2);
                for (int i = 0; i < attempts; i++) {
                    Vector2Int position = new(_random.Range(house.Area.xMin - reach, house.Area.xMax + reach - size.x), _random.Range(house.Area.yMin - reach, house.Drawn.yMax + reach - size.y));
                    RectInt area = new(position, size);
                    if (IsOpen(new RectInt(position - Vector2Int.one * margin, size + Vector2Int.one * (2 * margin))) && !IsAtStreet(area.center)) {
                        FillGarden(house, area);
                        break;
                    }
                }
            }
        }

        // Огород прячут во дворе, у самой улицы его никто не копает
        private bool IsAtStreet(Vector2 center) {
            const float distance = 20f;
            return _plan.Roads.Any(r => !r.IsDrive && !r.IsLane && !r.IsYard && CityCurve.GetNearest(r.Points, center).distance < r.Reach + distance);
        }

        private void FillGarden(PlacedHouse house, RectInt area) {
            const int gateWidth = 2, bushStep = 2, toBeds = 3;
            _plan.Gardens.Add(area);
            FurnitureShape bed = FurnitureShapes.Get(FurnitureType.VegetableBed);
            // Напротив калитки грядки нет, иначе не войти
            int gate = area.xMin + toBeds + _random.Range(0, (area.width - 2 * toBeds + 1) / (bed.Width + 1) - 1) * (bed.Width + 1);
            AddFenceRow(house, area.xMin, gate, area.yMin);
            AddFenceRow(house, gate + gateWidth, area.xMax, area.yMin);
            AddFenceRow(house, area.xMin, area.xMax, area.yMax - 1);
            for (int y = area.yMin + 2; y + bed.Depth < area.yMax - 1; y += bed.Depth + 2) {
                for (int x = area.xMin + toBeds; x + bed.Width <= area.xMax - toBeds; x += bed.Width + 1) {
                    if (_random.Chance(0.95f) && (x != gate || y != area.yMin + 2)) {
                        TryAdd(FurnitureType.VegetableBed, x, y);
                    }
                }
            }

            foreach (int x in new[] { area.xMin, area.xMax - 3 }) {
                for (int y = area.yMin + 1; y < area.yMax - 2; y += bushStep) {
                    TryAdd(FurnitureType.Bush, x, y);
                }
            }

            _plan.AddWorn(new Vector2(area.xMin + 4, area.center.y), new Vector2(area.xMax - 5, area.center.y), area.height * 0.7f);
        }

        // Бельё сушат во дворе между столбами, на открытом месте
        private void AddClothesline(PlacedHouse house) {
            const int attempts = 80, reach = 30, gap = 2;
            if (!_random.Chance(house.Plan.IsLowRise ? 0.9f : 0.6f)) {
                return;
            }

            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.Clothesline);
            for (int i = 0; i < attempts; i++) {
                Vector2Int position = new(_random.Range(house.Area.xMin - reach, house.Area.xMax + reach), _random.Range(house.Area.yMin - reach - 10, house.Area.yMin + reach));
                // Позади ничего не заслоняет, а две верёвки подряд висят рядом
                int count = _random.Range(1, 2);
                RectInt area = new(position, new Vector2Int(shape.Width * count + (count - 1), shape.Depth));
                if (!IsOpen(new RectInt(area.xMin - gap, area.yMin - gap, area.width + 2 * gap, Mathf.CeilToInt(shape.Height) + gap + 1)) || IsAtStreet(area.center)) {
                    continue;
                }

                for (int j = 0; j < count; j++) {
                    TryAdd(FurnitureType.Clothesline, position.x + j * (shape.Width + 1), position.y);
                }

                _plan.AddWorn(area.min, new Vector2(area.xMax - 1, area.yMin), 4f);
                return;
            }
        }

        // Доски у сарая или за домом, пень на месте старого дерева, клумба в покрышке
        private void AddJunk(PlacedHouse house) {
            const int attempts = 40, reach = 22, nearWall = 2;
            foreach ((FurnitureType type, float chance) in new[] { (FurnitureType.Stump, 0.7f), (FurnitureType.TyreBed, 0.6f), (FurnitureType.Boards, house.Plan.IsLowRise ? 0.6f : 0.25f) }) {
                if (!_random.Chance(chance)) {
                    continue;
                }

                FurnitureShape shape = FurnitureShapes.Get(type);
                for (int i = 0; i < attempts; i++) {
                    Vector2Int position = new(_random.Range(house.Area.xMin - reach, house.Area.xMax + reach), _random.Range(house.Area.yMin - reach, house.Area.yMax + reach));
                    // Доски кладут под стену сарая
                    PlacedHouse shed = _plan.Houses.FirstOrDefault(h => h.Plan.IsSheds && (h.Area.center - house.Area.center).magnitude < 90f);
                    if (type == FurnitureType.Boards && shed != null) {
                        position = _random.Chance(0.5f) ? new Vector2Int(shed.Area.xMin - shape.Width - 1, shed.Area.yMin + nearWall) : new Vector2Int(shed.Area.xMax + 1, shed.Area.yMin + nearWall);
                    }

                    RectInt wide = new(position - Vector2Int.one, new Vector2Int(shape.Width + 2, shape.Depth + 3));
                    if (type == FurnitureType.Boards && shed != null ? _plan.IsFree(new RectInt(position, new Vector2Int(shape.Width, shape.Depth))) && !_plan.Objects.Any(o => o.Type == FurnitureType.Boards && Vector2Int.Distance(o.Position, position) < shed.Area.width + 10) : IsOpen(wide)) {
                        TryAdd(type, position.x, position.y);
                        break;
                    }
                }
            }
        }

        // Вкопанные покрышки отделяют площадку от проезда: ряд вдоль ближнего к нам края
        private void AddTyres() {
            const float chance = 0.7f;
            const int aside = 2, above = 4;
            int width = FurnitureShapes.Get(FurnitureType.Tyres).Width;
            foreach (RectInt area in _plan.Playgrounds.Where(_ => _random.Chance(chance))) {
                int count = _random.Range(2, 3), start = _random.Range(area.xMin, Mathf.Max(area.xMin, area.xMax - count * width));
                // Рядом висит бельё или стоит что-то ещё: ряд слился бы с ним
                RectInt around = new(start - aside, area.yMin - 3 - above, count * width + 2 * aside, 2 * above);
                if (_plan.Objects.Any(o => o.Drawn.Overlaps(around) && !area.Overlaps(o.Footprint))) {
                    continue;
                }

                for (int i = 0; i < count; i++) {
                    TryAdd(FurnitureType.Tyres, start + i * width, area.yMin - 3);
                }
            }
        }

        // На земле у проезда, а не в кармане
        private void AddLooseCars(PlacedHouse house) {
            const int attempts = 60, reach = 26, maxCars = 2, toDrive = 3;
            for (int count = _random.Range(0, maxCars); count > 0; count--) {
                for (int i = 0; i < attempts; i++) {
                    RectInt area = new(_random.Range(house.Area.xMin - reach, house.Area.xMax + reach - CarWidth), _random.Range(house.Area.yMin - reach, house.Area.yMax + reach), CarWidth, CarDepth);
                    RectInt wide = new(area.xMin - 1, area.yMin - 1, area.width + 2, area.height + 3);
                    if (!IsOpen(wide) || !new RectInt(area.xMin, area.yMin - toDrive, area.width, area.height + 2 * toDrive).GetCells().Any(_plan.RoadCells.Contains)) {
                        continue;
                    }

                    AddCar(area.position);
                    _plan.AddWorn(new Vector2(area.xMin, area.center.y), new Vector2(area.xMax, area.center.y), 4f);
                    break;
                }
            }
        }

        // Вдоль бордюра там, где улица идёт почти ровно: машины нарисованы только сбоку
        private void ParkAlongStreets() {
            const float step = 13f, chance = 0.22f, maxSlope = 0.12f, toKerb = 2.4f;
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                float length = CityCurve.GetLength(road.Points);
                foreach (int side in new[] { -1, 1 }) {
                    for (float along = step; along < length - step; along += step) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                        if (Mathf.Abs(direction.y) > maxSlope || !_random.Chance(chance)) {
                            continue;
                        }

                        Vector2 place = point + Vector2.Perpendicular(direction) * (side * (road.Width / 2f - toKerb));
                        Vector2Int position = Vector2Int.RoundToInt(place - new Vector2(CarWidth / 2f, CarDepth / 2f));
                        RectInt wide = new(position.x - 1, position.y - 1, CarWidth + 2, CarDepth + 3);
                        bool isAtHouses = _plan.Houses.Any(h => (h.Area.center - place).magnitude < 60f), isAtStop = _plan.Pavilions.Any(p => (p.Footprint.center - place).magnitude < 26f);
                        bool isAtCrossing = _plan.Roads.Any(r => r != road && CityCurve.GetNearest(r.Points, place).distance < r.Reach + CarWidth);
                        if (isAtHouses && !isAtStop && !isAtCrossing && wide.GetCells().All(_plan.IsWalkable)) {
                            AddCar(position);
                        }
                    }
                }
            }
        }

        private void AddCar(Vector2Int position) {
            _plan.AddObject(new FurniturePlan { Type = _random.Pick(Cars), Position = position, IsMirrored = _random.Chance(0.5f), View = _random.Next(CarColors) });
        }

        // Газона у дома нет: вдоль проездов съезжают на землю, под окнами и во дворе натоптано
        private void WearYard(PlacedHouse house) {
            const int reach = 34;
            foreach (Vector2 door in GetDoorsteps(house)) {
                _plan.AddWorn(door, door, 5.5f);
            }

            RectInt near = new(house.Area.min - Vector2Int.one * reach, house.Area.size + Vector2Int.one * (2 * reach));
            for (int i = _random.Range(10, 15); i > 0; i--) {
                Vector2 from = new(_random.Range(near.xMin, near.xMax), _random.Range(near.yMin, near.yMax));
                Vector2 to = from + new Vector2(_random.Range(-18, 18), _random.Range(-9, 9));
                if (_plan.Houses.Any(h => (h.Plan.IsPrivate || h.Plan.IsPublic) && (h.Plot.Contains(Vector2Int.RoundToInt(from)) || h.Plot.Contains(Vector2Int.RoundToInt(to))))) {
                    continue;
                }

                _plan.AddWorn(from, to, _random.Range(6f, 13f));
            }
        }

        // Свободно, не за домом и не на чужом участке
        private bool IsOpen(RectInt area) {
            return !_plan.Houses.Any(h => h.Drawn.Overlaps(area) || h.Plot.Overlaps(area)) && !_plan.Playgrounds.Any(area.Overlaps) && !_plan.Gardens.Any(area.Overlaps) && _plan.IsFree(area);
        }

        private void TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (_plan.IsFree(item.Footprint) && !_plan.IsTouchingPavilion(item.Drawn)) {
                _plan.AddObject(item);
            }
        }
    }
}
