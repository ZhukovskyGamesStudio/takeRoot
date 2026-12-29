using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Ничья земля вокруг домов с подъездами: тротуары вдоль подъездов, мощёные дорожки через двор и машины вдоль улиц
    public class CommonGroundPlanner {
        // Дорожка вдоль подъездов: от стены до середины
        public const float FootwayDistance = 4.85f, FootwayHalfWidth = 0.8f;

        // Клеток от стены до середины дорожки: ближе только у самой двери
        private const int ToWall = 8;

        // Полоса газона вокруг площадки
        private const int ToGround = 4, ToLot = 4;

        // Машина боком к нам и вдоль экрана
        private static readonly Vector2Int CarAcross = new(9, 3), CarAlong = new(4, 8);

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly List<PlacedHouse> _houses;

        // Главные тропы, от них отходят остальные
        private readonly List<List<Vector2>> _mainTrails = new();

        private readonly List<RectInt> _sportsGrounds = new();
        private readonly List<SportsKind> _sports = new();

        // Чем занято спортивное поле. Земляное без покрытия и без линий
        private enum SportsKind {
            FootballGreen,
            BasketballBlue,
            BasketballAsphalt,
            Dirt,
            FootballRed
        }

        public CommonGroundPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
            _houses = plan.Houses.Where(h => h.Plan.IsApartments).ToList();
        }

        public void PlanAll() {
            foreach (RectInt ground in _plan.Playgrounds.Where(g => !_plan.IsNearTrail(g)).ToList()) {
                TryAddApproach(ground);
            }

            AddSportsGrounds();
            AddTrainers();
            foreach (PlacedHouse house in _houses) {
                AddMainTrail(house);
            }

            // Из большого дома расходятся в разные стороны
            foreach (PlacedHouse house in _houses.Where(h => GetDoorsteps(h).Count() > 1)) {
                AddMainTrail(house);
            }

            foreach (PlacedHouse house in _houses) {
                AddShortcuts(house);
            }

            AddWastelandTrails();
            ParkAlongStreets();
            RemoveDoubles();
            RemoveScraps();
            TrimEnds();
            LeadToPockets();
            OpenPockets();
            AddCarpetRack();
        }

        // Площадки с воротами и турниками на пустых газонах. Ворота нарисованы только анфас, поэтому поле всегда длинной стороной вглубь
        private void AddSportsGrounds() {
            const int housesPerGround = 5, toWindows = 20;
            for (int left = Mathf.CeilToInt(_houses.Count / (float)housesPerGround); left > 0; left--) {
                SportsKind kind = PickSports();
                // У ворот ширина нечётная, у щита чётная: так они встают на ось поля
                Vector2Int size = new(kind is SportsKind.BasketballBlue or SportsKind.BasketballAsphalt ? 24 : 25, 42);
                // Мяч не долетает до окон и дверей
                if (FindGround(size, toWindows, kind != SportsKind.Dirt) is { } place) {
                    AddSportsGround(place, kind);
                }
            }
        }

        // Во дворах рядом поля разные
        private SportsKind PickSports() {
            bool isRed = new SurfacePicker(_random, _plan).IsRedAllowed();
            List<SportsKind> kinds = ((SportsKind[])System.Enum.GetValues(typeof(SportsKind))).Where(k => k != SportsKind.FootballRed || isRed).ToList();
            List<SportsKind> left = kinds.Where(k => !_sports.Contains(k)).ToList();
            SportsKind kind = _random.Pick(left.Count > 0 ? left : kinds.Where(k => k != SportsKind.BasketballAsphalt && k != _sports[^1]).ToList());
            _sports.Add(kind);
            return kind;
        }

        // Место на пустом газоне, к которому есть подход. Дорожку к нему прокладывает сразу
        private RectInt? FindGround(Vector2Int size, int toWindows, bool isPaved) {
            const int step = 3, toHouse = 80, apart = 150, toWall = 6, tries = 20, besideGround = 8, open = 20;
            List<RectInt> drawn = _plan.Houses.Select(h => new RectInt(h.Drawn.xMin - toWall, h.Drawn.yMin - toWindows, h.Drawn.width + 2 * toWall, h.Drawn.height + toWindows + 4)).ToList();
            List<RectInt> places = new();
            for (int x = _plan.Area.xMin + step; x + size.x < _plan.Area.xMax; x += step) {
                for (int y = _plan.Area.yMin + step; y + size.y < _plan.Area.yMax; y += step) {
                    RectInt place = new(x, y, size.x, size.y);
                    bool isSuitable = !drawn.Any(place.Overlaps) && !_plan.Houses.Any(h => h.Plot.Overlaps(place) || h.Grounds.Overlaps(place)) && _sportsGrounds.All(g => (g.center - place.center).magnitude > apart) && _houses.Any(h => (h.Area.center - place.center).magnitude < toHouse);
                    if (isSuitable && !_plan.Playgrounds.Any(g => new RectInt(g.xMin - besideGround, g.yMin - besideGround, g.width + 2 * besideGround, g.height + 2 * besideGround).Overlaps(place)) && !_plan.IsNearRoad(place) && _plan.IsFree(place) && !_plan.IsNearTrail(place)) {
                        places.Add(place);
                    }
                }
            }

            // Сначала места, где и до глухой стены далеко
            List<RectInt> walls = _plan.Houses.Select(h => new RectInt(h.Drawn.xMin - open, h.Drawn.yMin, h.Drawn.width + 2 * open, h.Drawn.height)).ToList();
            foreach (RectInt place in places.OrderBy(p => walls.Any(p.Overlaps)).ThenBy(p => _houses.Min(h => (h.Area.center - p.center).magnitude) + _random.Range(0f, 6f)).Take(tries)) {
                if (TryAddApproach(place, isPaved)) {
                    return place;
                }
            }

            return null;
        }

        // Дорожка от подъезда, улицы или другой дорожки
        private bool TryAddApproach(RectInt place, bool isPaved = true) {
            const int nearest = 6, toField = 7;
            List<Vector2> starts = _houses.SelectMany(GetDoorsteps).Concat(_houses.SelectMany(GetStreetEnds)).Concat(_plan.Trails.Where(t => t.IsPaved).Select(t => CityCurve.GetPoint(t.Points, CityCurve.GetLength(t.Points) / 2f).point)).Distinct().ToList();
            List<Vector2> way = starts.OrderBy(d => (d - GetNearestEdge(place, d)).sqrMagnitude).Take(nearest).Select(d => FindWay(d, GetNearestEdge(place, d))).FirstOrDefault(w => w != null);
            if (way == null) {
                return false;
            }

            if (!isPaved) {
                // Без покрытия тропа доходит до вытоптанной земли
                way.Add(new Vector2(Mathf.Clamp(way[^1].x, place.xMin + toField, place.xMax - toField), Mathf.Clamp(way[^1].y, place.yMin + toField, place.yMax - toField)));
            }

            AddWay(way, TrailLine.Narrow, isPaved);
            return true;
        }

        private void AddSportsGround(RectInt ground, SportsKind kind) {
            const int edge = 2;
            _sportsGrounds.Add(ground);
            _plan.Playgrounds.Add(ground);
            FurnitureShape bars = FurnitureShapes.Get(FurnitureType.ChinUpBars);
            RectInt field = SurfacePaint.GetField(ground);
            if (kind != SportsKind.Dirt) {
                _plan.Surfaces.Add(ground);
                _plan.SurfaceKinds[ground] = kind switch { SportsKind.FootballGreen => SurfaceKind.FootballGreen, SportsKind.BasketballBlue => SurfaceKind.BasketballBlue, SportsKind.BasketballAsphalt => SurfaceKind.BasketballAsphalt, _ => SurfaceKind.RedRubber };
            } else {
                const float toEnd = 7f, radius = 9f;
                _plan.AddWorn(new Vector2(ground.center.x, field.yMin + toEnd), new Vector2(ground.center.x, field.yMax - toEnd), radius);
            }

            if (kind is SportsKind.BasketballBlue or SportsKind.BasketballAsphalt) {
                int hoopX = ground.xMin + (ground.width - FurnitureShapes.Get(FurnitureType.HoopFar).Width) / 2;
                _plan.AddObject(new FurniturePlan { Type = FurnitureType.HoopFar, Position = new Vector2Int(hoopX, field.yMax) });
                _plan.AddObject(new FurniturePlan { Type = FurnitureType.HoopNear, Position = new Vector2Int(hoopX, field.yMin - 1) });
            } else {
                // Штанги стоят на линии ворот
                FurnitureShape goal = FurnitureShapes.Get(FurnitureType.GoalFar);
                int goalX = ground.xMin + (ground.width - goal.Width) / 2;
                _plan.AddObject(new FurniturePlan { Type = FurnitureType.GoalFar, Position = new Vector2Int(goalX, ground.yMax - edge - goal.Depth + 1) });
                _plan.AddObject(new FurniturePlan { Type = FurnitureType.GoalNear, Position = new Vector2Int(goalX, field.yMin - 1) });
                if (kind == SportsKind.FootballRed) {
                    PublicGroundPlanner.AddFieldMarking(_plan, field, goalX, goal.Width);
                }
            }

            // Турник с одного края, лавки на траве вдоль длинной стороны
            int last = ground.xMax - edge;
            bool isMirrored = _random.Chance(0.5f);
            _plan.AddObject(new FurniturePlan { Type = FurnitureType.ChinUpBars, Position = new Vector2Int(isMirrored ? last - bars.Width : ground.xMin + edge, ground.yMin + edge) });
            FurnitureShape bench = FurnitureShapes.Get(FurnitureType.Bench);
            const int apart = 8;
            int middle = Mathf.RoundToInt(ground.center.y);
            foreach (int x in new[] { ground.xMin - 1 - bench.Width, ground.xMax + 1 }.OrderBy(_ => _random.Next())) {
                List<FurniturePlan> benches = new[] { middle - apart / 2, middle + apart / 2 }.Select(y => new FurniturePlan { Type = FurnitureType.Bench, Position = new Vector2Int(x, y) }).ToList();
                if (benches.All(b => _plan.IsFree(b.Footprint) && !_plan.IsNearTrail(b.Footprint, 1) && !_plan.Houses.Any(h => h.Drawn.Overlaps(b.Footprint)))) {
                    benches.ForEach(_plan.AddObject);
                    break;
                }
            }
        }

        // Три тренажёра одного цвета в ряд, одна такая площадка на несколько домов
        private void AddTrainers() {
            const int housesEnough = 3, toWindows = 9, edge = 2, views = 2, row = 3;
            Vector2Int size = new(22, 8);
            if (_houses.Count < housesEnough || FindGround(size, toWindows, true) is not { } ground) {
                return;
            }

            _plan.Playgrounds.Add(ground);
            new SurfacePicker(_random, _plan).AddTrainers(ground);
            List<FurnitureType> trainers = new[] { FurnitureType.TrainerWalker, FurnitureType.TrainerPress, FurnitureType.TrainerBench }.OrderBy(_ => _random.Next()).ToList();
            int view = _random.Next(views), gap = (size.x - 2 * edge - trainers.Sum(t => FurnitureShapes.Get(t).Width)) / (trainers.Count - 1), x = ground.xMin + edge;
            foreach (FurnitureType trainer in trainers) {
                _plan.AddObject(new FurniturePlan { Type = trainer, Position = new Vector2Int(x, ground.yMin + row), View = view, IsMirrored = trainer == FurnitureType.TrainerBench && _random.Chance(0.5f) });
                x += FurnitureShapes.Get(trainer).Width + gap;
            }
        }

        // Ковёр выбивают на траве недалеко от подъезда, в стороне от детей, дорожек, трансформатора и газа. На клетку хватает одного
        private void AddCarpetRack() {
            const int reach = 40, step = 2, aside = 3, before = 5, behind = 6, toChildren = 8, toWall = 4, toWindows = 9, toNetworks = 20;
            FurnitureShape rack = FurnitureShapes.Get(FurnitureType.CarpetRack);
            List<RectInt> taken = _plan.Playgrounds.Select(g => Widen(g, toChildren, toChildren)).Concat(_plan.Houses.Select(h => h.Plan.IsPrivate ? h.Plot : Widen(h.Drawn, toWall, toWindows))).Concat(_plan.Houses.Select(h => h.Grounds)).Concat(_plan.Gardens)
                .Concat(_plan.Objects.Where(o => o.Type is FurnitureType.TransformerKiosk or FurnitureType.GasCabinet).Select(o => Widen(o.Drawn, toNetworks, toNetworks))).ToList();
            foreach (Vector2 door in _houses.SelectMany(GetDoorsteps).OrderBy(_ => _random.Next())) {
                Vector2Int start = Vector2Int.RoundToInt(door);
                foreach (Vector2Int shift in new RectInt(-reach, -reach, 2 * reach, 2 * reach).GetCells().Where(s => s.x % step == 0 && s.y % step == 0).OrderBy(s => s.sqrMagnitude)) {
                    Vector2Int position = start + shift;
                    RectInt wide = new(position.x - aside, position.y - before, rack.Width + 2 * aside, before + behind);
                    if (taken.Any(wide.Overlaps) || !_plan.IsFree(wide)) {
                        continue;
                    }

                    FurniturePlan item = new() { Type = FurnitureType.CarpetRack, Position = position };
                    _plan.AddObject(item);
                    Vector2 front = new(position.x + rack.Width / 2f - 0.5f, position.y - 1f);
                    _plan.AddWorn(front + Vector2.left, front + Vector2.right, aside);
                    return;
                }
            }

            static RectInt Widen(RectInt area, int by, int below) => new(area.xMin - by, area.yMin - below, area.width + 2 * by, area.height + by + below);
        }

        // Если от крыльца уже идёт тропа через двор, короткая рядом с ней не нужна
        private void RemoveDoubles() {
            const float porch = 14f, beside = 6f;
            foreach (TrailLine trail in _plan.Trails.Where(t => !t.IsPaved && CityCurve.GetLength(t.Points) < porch).ToList()) {
                TrailLine longer = _plan.Trails.FirstOrDefault(t => CityCurve.GetLength(t.Points) >= porch && Vector2.Distance(t.Points[0], trail.Points[0]) < beside + 1f && trail.Points.All(p => CityCurve.GetNearest(t.Points, p).distance < beside));
                if (longer != null) {
                    longer.Points.Insert(0, trail.Points[0]);
                    _plan.Trails.Remove(trail);
                }
            }
        }

        // От первого подъезда до последнего, между цветником и проездом
        public static void AddFootway(DistrictPlan plan, PlacedHouse house) {
            RectInt area = house.Area;
            List<Vector2> doors = house.Plan.Passages.Where(p => p.IsEntrance).Select(p => house.Position + p.Area.center - Vector2.one / 2f).ToList();
            if (doors.Count < 2) {
                return;
            }

            if (!house.Plan.IsEndOn) {
                AddWay(new(doors.Min(d => d.x), area.yMin - FootwayDistance), new(doors.Max(d => d.x), area.yMin - FootwayDistance));
                return;
            }

            float x = house.Plan.Entrances == Side.West ? area.xMin - FootwayDistance : area.xMax - 1 + FootwayDistance;
            AddWay(new(x, doors.Min(d => d.y)), new(x, doors.Max(d => d.y)));

            // На дорожке ничего не ставят
            void AddWay(Vector2 from, Vector2 to) {
                plan.AddTrail(new List<Vector2> { from, to }, FootwayHalfWidth, true);
                // Часто лежит у самого бордюра: это тротуар, его не режут и не убирают кусками
                plan.Trails[^1].IsAtKerb = true;
                Vector2Int min = Vector2Int.RoundToInt(Vector2.Min(from, to)), max = Vector2Int.RoundToInt(Vector2.Max(from, to));
                plan.Paths.UnionWith(new RectInt(min, max - min + Vector2Int.one).GetCells().Where(c => plan.Area.Contains(c) && !plan.RoadCells.Contains(c)));
            }
        }

        // Дорога скрывает дорожку. Короткие куски, которые торчат из-под неё, выглядят пятнами
        private void RemoveScraps() {
            const float shortest = 8f, porch = 20f;
            const int under = 4;
            foreach (TrailLine trail in _plan.Trails.Where(t => !t.IsAtKerb && !t.IsPatch).ToList()) {
                List<Vector2> way = Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(trail.Points)) + 1).Select(i => CityCurve.GetPoint(trail.Points, i).point).ToList();
                bool[] isHidden = way.Select(p => _plan.RoadCells.Contains(Vector2Int.RoundToInt(p)) || !_plan.Area.Contains(Vector2Int.RoundToInt(p))).ToArray();
                if (isHidden.All(h => !h) || way.Count < porch) {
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
                        _plan.AddTrail(way.GetRange(from, to - from + 1), trail.HalfWidth, trail.IsPaved);
                    }

                    start = end;
                }
            }
        }

        // Дорожка кончается на тротуаре: скруглённый конец не торчит с другой его стороны на газоне
        private void TrimEnds() {
            const float step = 0.5f, longest = 8f;
            foreach (TrailLine trail in _plan.Trails.Where(t => t.IsPaved && !t.IsAtKerb && !t.IsPatch && CityCurve.GetLength(t.Points) > longest)) {
                Trim(trail);
                trail.Points.Reverse();
                Trim(trail);
                trail.Points.Reverse();
            }

            void Trim(TrailLine trail) {
                Vector2 end = trail.Points[^1];
                foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                    float inner = road.Reach - road.Sidewalk + Mathf.Min(trail.HalfWidth, road.Sidewalk / 2f), distance = CityCurve.GetNearest(road.Points, end).distance;
                    if (distance >= inner || distance < road.Width / 2f - trail.HalfWidth) {
                        continue;
                    }

                    float length = CityCurve.GetLength(trail.Points);
                    for (float back = step; back < longest; back += step) {
                        if (CityCurve.GetNearest(road.Points, CityCurve.GetPoint(trail.Points, length - back).point).distance >= inner) {
                            trail.Points = CityCurve.Cut(trail.Points, 0f, length - back);
                            return;
                        }
                    }
                }
            }
        }

        // У скруглённого угла кармана бордюр срезал бы дорожку наискось: она выходит на прямой край
        private void LeadToPockets() {
            const float step = 0.5f, longest = 16f, corner = 5f, straight = 3f, approach = 6f, margin = 1.5f;
            foreach (RoadLine pocket in _plan.Roads.Where(r => r.IsPocket && r.Width != CourtyardPlanner.DriveWidth)) {
                Vector2 start = pocket.Points[0], along = (pocket.Points[^1] - start).normalized, aside = Vector2.Perpendicular(along);
                float length = Vector2.Distance(start, pocket.Points[^1]), half = pocket.Width / 2f;
                foreach (TrailLine trail in _plan.Trails.Where(t => t.IsPaved && !t.IsAtKerb && t.HalfWidth <= TrailLine.Wide)) {
                    Lead(trail);
                    trail.Points.Reverse();
                    Lead(trail);
                    trail.Points.Reverse();
                }

                void Lead(TrailLine trail) {
                    float whole = CityCurve.GetLength(trail.Points);
                    for (float at = Mathf.Max(0f, whole - longest); at <= whole; at += step) {
                        Vector2 point = CityCurve.GetPoint(trail.Points, at).point - start;
                        float place = Vector2.Dot(point, along), side = Vector2.Dot(point, aside);
                        if (Mathf.Abs(side) > half + margin || place < -corner || place > length + corner) {
                            continue;
                        }

                        float from = at - approach;
                        if (place >= straight && place <= length - straight || from <= 0f || Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(trail.Points, from).point - start, aside)) < half + margin) {
                            return;
                        }

                        List<Vector2> way = CityCurve.Cut(trail.Points, 0f, from);
                        way.Add(start + along * Mathf.Clamp(place, straight, length - straight) + aside * (Mathf.Sign(side) * (half - margin)));
                        trail.Points = way;
                        _plan.Paths.UnionWith(GetWayCells(way).Where(c => !_plan.RoadCells.Contains(c)));
                        return;
                    }
                }
            }
        }

        // Напротив дорожки в кармане и на стоянке не паркуются: иначе она выходит в дверцу машины
        private void OpenPockets() {
            const float back = 3f, aside = 3.2f;
            const int across = 12;
            List<RoadLine> pockets = _plan.Roads.Where(r => r.IsPocket).ToList();
            HashSet<Vector2Int> open = new();
            foreach (TrailLine trail in _plan.Trails) {
                float length = CityCurve.GetLength(trail.Points);
                foreach ((float at, float before) in new[] { (0f, Mathf.Min(back, length)), (length, Mathf.Max(0f, length - back)) }) {
                    Vector2 end = CityCurve.GetPoint(trail.Points, at).point, way = (end - CityCurve.GetPoint(trail.Points, before).point).normalized;
                    bool isAtLot = _plan.Lots.Any(l => end.x > l.xMin - back && end.x < l.xMax + back && end.y > l.yMin - back && end.y < l.yMax + back);
                    if (!isAtLot && !pockets.Any(r => CityCurve.GetNearest(r.Points, end).distance < r.Reach + back)) {
                        continue;
                    }

                    for (int i = 0; i < across; i++) {
                        foreach (float side in new[] { -aside, -aside / 2f, 0f, aside / 2f, aside }) {
                            open.Add(Vector2Int.RoundToInt(end + way * i + Vector2.Perpendicular(way) * side));
                        }
                    }
                }
            }

            _plan.RemoveObjects(o => CityCars.IsCar(o.Type) && open.Any(o.Footprint.Contains));
            // Линия между убранными местами вела бы пешехода посередине
            _plan.Markings.RemoveAll(m => m.height > m.width && _plan.Lots.Any(l => l.Contains(Vector2Int.RoundToInt(m.center))) && open.Contains(Vector2Int.RoundToInt(m.center)));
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

                AddWay(trail, TrailLine.Wide, true);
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
            const int aside = ToWall, behind = ToWall, reach = 34;
            foreach (PlacedHouse other in _houses.Where(h => h != house && !h.Plan.IsEndOn)) {
                foreach (int x in new[] { other.Area.xMin - aside, other.Area.xMax - 1 + aside }) {
                    foreach (int down in Enumerable.Range(2, reach).Where(d => _plan.RoadCells.Contains(new Vector2Int(x, other.Area.yMin - d))).Take(1)) {
                        yield return (new Vector2(x, other.Drawn.yMax + behind), new Vector2(x, other.Area.yMin - down));
                    }
                }
            }
        }

        // Через газон протоптано напрямик: к ближней площадке, к магазину, ларьку и остановке
        private void AddShortcuts(PlacedHouse house) {
            const int minLength = 16, maxLength = 110;
            const float chance = 0.65f;
            Vector2 start = _random.Pick(GetDoorsteps(house).ToList());
            foreach (IEnumerable<Vector2> targets in new[] { _plan.Playgrounds.Select(p => GetNearestEdge(p, start)), GetErrands() }) {
                if (!_random.Chance(chance)) {
                    continue;
                }

                foreach (Vector2 target in targets.Where(t => Vector2.Distance(t, start) is > minLength and < maxLength).OrderBy(t => (t - start).sqrMagnitude)) {
                    if (TryAddShortcut(start, target)) {
                        break;
                    }
                }
            }
        }

        // Пустырь пересекают наискось, от улицы до улицы
        private void AddWastelandTrails() {
            const int attempts = 250, most = 4;
            const float step = 11f, minLength = 45f, maxLength = 150f, minSlope = 0.3f, apart = 20f;
            List<Vector2> ends = new();
            foreach (RoadLine road in _plan.Roads.Where(r => !r.IsYard && !r.IsTrack && !r.IsPocket)) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = step; along < length; along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                    foreach (int side in new[] { -1, 1 }) {
                        ends.Add(point + Vector2.Perpendicular(direction) * (side * (road.Reach - 1f)));
                    }
                }
            }

            ends.RemoveAll(e => !_plan.Area.Contains(Vector2Int.RoundToInt(e)));
            if (ends.Count == 0) {
                return;
            }

            List<List<Vector2>> trails = _plan.Trails.Where(t => CityCurve.GetLength(t.Points) > apart).Select(t => t.Points).ToList();
            for (int i = 0, added = 0; i < attempts && added < most; i++) {
                Vector2 from = _random.Pick(ends), to = _random.Pick(ends), way = (to - from).normalized, middle = (from + to) / 2f;
                bool isSuitable = Vector2.Distance(from, to) is > minLength and < maxLength && Mathf.Min(Mathf.Abs(way.x), Mathf.Abs(way.y)) > minSlope;
                if (!isSuitable || !_plan.IsFree(Vector2Int.RoundToInt(middle)) || trails.Any(t => CityCurve.GetNearest(t, middle).distance < apart) || FindWay(from, to, true) is not { } trail) {
                    continue;
                }

                AddWay(trail, TrailLine.Narrow, false);
                trails.Add(trail);
                added++;
            }
        }

        // Магазины, остановки и ларьки
        private IEnumerable<Vector2> GetErrands() {
            return _plan.Houses.Where(h => h.Plan.IsShop || h.Plan.IsSupermarket).SelectMany(h => GetDoorsteps(h).Take(1)).Concat(_plan.Pavilions.Select(GetPavilionStep));
        }

        // Остановка у бордюра, к ней выходят на тротуар
        private Vector2 GetPavilionStep(FurniturePlan pavilion) {
            Vector2 center = pavilion.Footprint.center;
            if (pavilion.Type is FurnitureType.Kiosk or FurnitureType.KioskModern) {
                return new Vector2(center.x, pavilion.Footprint.yMin - 2);
            }

            RoadLine road = _plan.Roads.Where(r => r.HasSidewalks).OrderBy(r => CityCurve.GetNearest(r.Points, center).distance).First();
            Vector2 point = CityCurve.GetPoint(road.Points, CityCurve.GetNearest(road.Points, center).along).point;
            return point + (center - point).normalized * (road.Reach - 1f);
        }

        private IEnumerable<Vector2> GetTargets(PlacedHouse house) {
            return _plan.Houses.Where(h => h != house && !h.Plan.IsPrivate && !h.Plan.IsPublic && h.Plan.Scheme != HouseScheme.Transformer).SelectMany(h => h.Plan.IsApartments ? GetDoorsteps(h) : GetDoorsteps(h).Take(1))
                .Concat(_plan.Pavilions.Select(GetPavilionStep));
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

        private bool TryAddShortcut(Vector2 from, Vector2 to) {
            if (FindWay(from, to, true) is not { } points) {
                return false;
            }

            AddWay(points, TrailLine.Narrow, false);
            return true;
        }

        private void AddWay(List<Vector2> points, float halfWidth, bool isPaved) {
            _plan.AddTrail(points, halfWidth, isPaved);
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
        private List<Vector2> FindWay(Vector2 from, Vector2 to, bool isTrodden = false) {
            const int bends = 8;
            const float doorstep = 7f, maxOnRoad = 0.3f, beside = 4f, alongRoad = 7f, parallel = 0.85f, maxAlongRoad = 0.35f;
            Vector2 aside = Vector2.Perpendicular(to - from).normalized;
            List<RectInt> drawn = _plan.Houses.Where(h => !h.Plan.IsPrivate).Select(h => new RectInt(h.Drawn.xMin - ToWall + 1, h.Drawn.yMin - ToWall + 1, h.Drawn.width + 2 * ToWall - 2, h.Drawn.height + 2 * ToWall - 2)).ToList();
            List<RectInt> grounds = _plan.Playgrounds.Select(g => new RectInt(g.xMin - ToGround, g.yMin - ToGround, g.width + 2 * ToGround, g.height + 2 * ToGround)).ToList();
            // Между дорожкой и бордюром стоянки полоса травы
            List<RectInt> lots = _plan.Lots.Select(l => new RectInt(l.xMin - ToLot, l.yMin - ToLot, l.width + 2 * ToLot, l.height + 2 * ToLot)).ToList();
            foreach (float bend in new[] { 0.06f, -0.06f, 0.18f, -0.18f, 0.32f, -0.32f }) {
                Vector2 middle = (from + to) / 2f + aside * (bend * Vector2.Distance(from, to));
                List<Vector2> points = Enumerable.Range(0, bends + 1).Select(i => i / (float)bends).Select(t => Vector2.Lerp(Vector2.Lerp(from, middle, t), Vector2.Lerp(middle, to, t), t)).ToList();
                points = isTrodden ? Wander(points) : points;
                float length = CityCurve.GetLength(points);
                List<Vector2> way = Enumerable.Range(0, Mathf.CeilToInt(length)).Select(i => CityCurve.GetPoint(points, i).point).ToList();
                // Тропа, уходящая под нарисованную крышу, выглядит путём сквозь дом
                if (way.Any(p => !IsAtEnd(p) && (drawn.Any(r => r.Contains(Vector2Int.RoundToInt(p))) || lots.Any(r => r.Contains(Vector2Int.RoundToInt(p)))))) {
                    continue;
                }

                if (!GetWayCells(points).All(c => _plan.IsWalkable(c) && !_plan.Houses.Any(h => (h.Plan.IsPrivate || h.Plan.IsPublic) && h.Plot.Contains(c)))) {
                    continue;
                }

                // Через улицу и по проезду тропу не топчут: от неё остались бы обрывки
                if (way.Count(p => _plan.RoadCells.Contains(Vector2Int.RoundToInt(p))) > way.Count * maxOnRoad || way.Any(p => !IsAtEnd(p) && _plan.Roads.Any(r => r.IsStreet && CityCurve.GetNearest(r.Points, p).distance < r.Reach)) ||
                    way.Any(p => Vector2.Distance(p, to) > doorstep && grounds.Any(area => area.Contains(Vector2Int.RoundToInt(p))) || Vector2.Distance(p, to) > 1.5f && _plan.Playgrounds.Any(area => area.Contains(Vector2Int.RoundToInt(p))))) {
                    continue;
                }

                // Вдоль дороги идут по самой дороге
                if (way.Count(p => !IsAtEnd(p) && _plan.Roads.Any(r => IsAlong(r, p, (to - from).normalized, alongRoad, parallel))) > way.Count * maxAlongRoad) {
                    continue;
                }

                // Рядом с тропой другую такую же не протаптывают
                if (way.Count(p => !IsAtEnd(p) && _plan.Trails.Any(t => CityCurve.GetNearest(t.Points, p).distance < beside)) > way.Count / 3) {
                    continue;
                }

                return points;
            }

            return null;

            bool IsAtEnd(Vector2 p) => Vector2.Distance(p, from) < doorstep || Vector2.Distance(p, to) < doorstep;
        }

        // Протоптанное не бывает ровным: тропа виляет на метр-полтора
        private static List<Vector2> Wander(List<Vector2> points) {
            const float step = 6f, bend = 13f, swing = 5.5f, calm = 12f;
            float length = CityCurve.GetLength(points);
            int count = Mathf.Max(2, Mathf.RoundToInt(length / step));
            Vector2 seed = points[0] * 0.37f + points[^1] * 0.21f;
            return Enumerable.Range(0, count + 1).Select(i => {
                float along = length * i / count;
                (Vector2 point, Vector2 direction) = CityCurve.GetPoint(points, along);
                float aside = (Mathf.PerlinNoise(seed.x + along / bend, seed.y) - 0.5f) * 2f * swing * Mathf.Clamp01(Mathf.Min(along, length - along) / calm);
                return point + Vector2.Perpendicular(direction) * aside;
            }).ToList();
        }

        private static bool IsAlong(RoadLine road, Vector2 point, Vector2 way, float distance, float parallel) {
            (float aside, float along) = CityCurve.GetNearest(road.Points, point);
            return aside < road.Reach + distance && Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(road.Points, along).direction, way)) > parallel;
        }

        // Вдоль бордюра там, где улица идёт почти ровно или почти прямо вглубь: наискось машины не нарисованы. С одной стороны, иначе между рядами не проехать
        private void ParkAlongStreets() {
            const float step = 13f, chance = 0.55f, maxSlope = 0.12f, toKerb = 2.4f, minWidth = 10f, toCrossing = 10f, toZebra = 10f;
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks && r.Width > minWidth)) {
                float length = CityCurve.GetLength(road.Points);
                int side = _random.Chance(0.5f) ? 1 : -1;
                FurniturePlan previous = null;
                for (float along = step; along < length - step; along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                    bool isAlong = Mathf.Abs(direction.x) <= maxSlope;
                    if (!isAlong && Mathf.Abs(direction.y) > maxSlope || !_random.Chance(chance)) {
                        continue;
                    }

                    Vector2Int size = isAlong ? CarAlong : CarAcross;
                    Vector2 place = point + Vector2.Perpendicular(direction) * (side * (road.Width / 2f - toKerb));
                    Vector2Int position = Vector2Int.RoundToInt(place - (Vector2)size / 2f);
                    RectInt wide = new(position.x - 1, position.y - 1, size.x + 2, size.y + 3);
                    bool isAtHouses = _plan.Houses.Any(h => (h.Area.center - place).magnitude < 60f), isAtStop = _plan.Pavilions.Any(p => (p.Footprint.center - place).magnitude < 26f);
                    bool isAtCrossing = _plan.Roads.Any(r => r != road && CityCurve.GetNearest(r.Points, place).distance < r.Reach + CarAcross.x / 2f + toCrossing);
                    // Ближе пяти метров к переходу не ставят
                    bool isAtZebra = _plan.Zebras.TryGetValue(road, out List<float> zebras) && zebras.Any(z => Mathf.Abs(z - along) < (ZebraPlanner.Width + (isAlong ? size.y : size.x)) / 2f + toZebra);
                    if (isAtHouses && !isAtZebra && !isAtStop && !isAtCrossing && wide.GetCells().All(_plan.IsWalkable)) {
                        // Движение правостороннее: у верхнего бордюра машина стоит капотом влево, у левого — носом к нам
                        previous = isAlong ? CityCars.CreateAlong(_random, position, place.x < point.x, previous) : CityCars.CreateAcross(_random, position, previous);
                        previous.IsMirrored = !isAlong && place.y > point.y;
                        _plan.AddObject(previous);
                    }
                }
            }
        }
    }
}
