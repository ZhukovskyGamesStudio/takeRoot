using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Двор пятиэтажки: проезд вдоль подъездов до ближайшей улицы, карман с машинами и детская площадка напротив дома
    public class CourtyardPlanner {
        // Проезд в четыре метра, до подъездов остаются лавочки и палисадник
        public const float DriveWidth = 8f;
        private const float PocketWidth = 7f;

        // Между торцом кармана и поворотом проезда остаётся газон, а не полоска из двух бордюров
        private const int PocketEnd = 10, SidePocketEnd = 13;
        private const int DriveDistance = 10, HalfDrive = 5, PocketShift = 5;
        // Колеи грунтовки, до которых доходит асфальт
        private const float DirtRutsWidth = 2.7f;
        private const int MaxOrders = 5;
        private readonly HashSet<string> _orders = new();
        private const int MaxExit = 90, MaxLane = 180, OutsideMap = 8;
        private const int CarPlace = 11, MaxCars = 6;
        private const float CarChance = 0.8f;

        // У дома торцом к нам проезд идёт вглубь, а машины стоят поперёк него
        private const float SidePocketWidth = 13f;
        private const int SidePocketShift = 10, SideCarPlace = 7, MaxSideCars = 5;

        private const int PlaygroundGap = 3, BenchGap = 5, FrontRowDepth = 8, MaxPlaygroundDistance = 34, TownViews = 2;
        private static readonly Vector2Int BigPlayground = new(30, 16), SmallPlayground = new(20, 16);

        // Выезд часто на обе стороны
        private const float ThroughChance = 0.65f;

        // Полоса места на стоянке
        public const float LineWidth = 0.22f;

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        // Места в кармане: левые клетки под машинами
        private readonly Dictionary<PlacedHouse, List<Vector2Int>> _pockets = new();
        private RectInt _court;

        // К чьему крыльцу ищется проезд: через чужой огороженный участок его не ведут
        private PlacedHouse _owner;

        public CourtyardPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Пусто, если улица проходит у самых подъездов или выехать некуда
        public List<RoadLine> AddDrive(PlacedHouse house) {
            if (house.Plan.IsEndOn) {
                return AddSideDrive(house);
            }

            RectInt area = house.Area;
            int y = area.yMin - DriveDistance;
            List<RoadLine> roads = new();
            if (FindCourt(new Vector2(area.center.x, y)) is var (_, point)) {
                y = Mathf.RoundToInt(point.y);
            } else if (IsClear(new RectInt(area.xMin, y - HalfDrive, area.width, HalfDrive * 2)) && FindDrive(area.xMin, area.xMax, y, false) is { } points) {
                roads.Add(new RoadLine { Points = points, Width = DriveWidth, IsDrive = true, Name = house.StreetName });
            } else {
                return roads;
            }

            int pocketY = y - PocketShift;
            // Общий проезд лежит не по целым клеткам и может задеть карман краем: это не помеха.
            // У поворота проезда места меньше, тогда карман короче
            // Где проезд сворачивает вниз, между ним и карманом остаётся газон: у вплотную стоящих торчал бы огрызок бордюра
            const float lawn = 5f, step = 1f;
            List<float> turns = roads.Concat(_plan.Roads.Where(r => !r.IsPocket)).SelectMany(r => Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(r.Points) / step)).Select(i => CityCurve.GetPoint(r.Points, i * step).point))
                .Where(p => p.y < y - 2f && p.y > pocketY - PocketWidth).Select(p => p.x).ToList();
            float reach = PocketWidth / 2f + HalfDrive + lawn;
            for (int count = Mathf.Min(MaxCars, (area.width - 14) / CarPlace); count > 1; count--) {
                int length = count * CarPlace;
                List<int> starts = Enumerable.Range(area.xMin + 7, area.width - 13 - length).Where(x => IsClear(new RectInt(x - PocketEnd, pocketY - 5, length + 2 * PocketEnd, 4)) && !turns.Any(t => t > x - reach && t < x + length + reach)).ToList();
                if (starts.Count == 0) {
                    continue;
                }

                int start = _random.Pick(starts);
                _pockets[house] = Enumerable.Range(0, count).Select(i => new Vector2Int(start + i * CarPlace, pocketY - 3)).ToList();
                roads.Add(new RoadLine { Points = new List<Vector2> { new(start, pocketY), new(start + length, pocketY) }, Width = PocketWidth, IsPocket = true, IsDrive = true, Name = house.StreetName });
                for (int i = 1; i < count; i++) {
                    _plan.Markings.Add(new Rect(start + i * CarPlace - 1.5f, pocketY - PocketWidth / 2f, LineWidth, PocketWidth - 1f));
                }

                break;
            }

            return roads;
        }

        // Дом стоит у общего проезда двора
        private (RoadLine road, Vector2 point)? FindCourt(Vector2 front) {
            const float maxDistance = 4f;
            foreach (RoadLine road in _plan.Roads.Where(r => r.IsCourt)) {
                (float distance, float along) = CityCurve.GetNearest(road.Points, front);
                if (distance < maxDistance) {
                    return (road, CityCurve.GetPoint(road.Points, along).point);
                }
            }

            return null;
        }

        private static int GetOutside(PlacedHouse house) => house.Plan.Entrances == Side.West ? -1 : 1;

        // Середина проезда вдоль боковых подъездов
        private static int GetSideDriveX(PlacedHouse house) => GetOutside(house) < 0 ? house.Area.xMin - DriveDistance : house.Area.xMax - 1 + DriveDistance;

        private List<RoadLine> AddSideDrive(PlacedHouse house) {
            // Карман не кончается вровень с проездом: иначе у бордюра ступенька
            const int margin = 14;
            RectInt area = house.Area;
            int x = GetSideDriveX(house);
            List<RoadLine> roads = new();
            if (FindCourt(new Vector2(x, area.center.y)) is var (_, point)) {
                x = Mathf.RoundToInt(point.x);
            } else if (IsClear(new RectInt(x - HalfDrive, area.yMin, HalfDrive * 2, area.height)) && FindDrive(area.yMin, area.yMax, x, true) is { } points) {
                roads.Add(new RoadLine { Points = points, Width = DriveWidth, IsDrive = true, Name = house.StreetName });
            } else {
                return roads;
            }

            int count = Mathf.Min(MaxSideCars, (area.height - margin * 2) / SideCarPlace), length = count * SideCarPlace;
            int start = area.yMin + _random.Range(margin, area.height - margin - length), pocketX = x + GetOutside(house) * SidePocketShift;
            int half = Mathf.CeilToInt(SidePocketWidth / 2f) + 1;
            int inner = x + GetOutside(house) * (HalfDrive + 1), outer = pocketX + GetOutside(house) * half;
            if (IsClear(new RectInt(Mathf.Min(inner, outer), start - SidePocketEnd, Mathf.Abs(outer - inner), length + 2 * SidePocketEnd))) {
                roads.Add(new RoadLine { Points = new List<Vector2> { new(pocketX, start), new(pocketX, start + length) }, Width = SidePocketWidth, IsPocket = true, IsDrive = true, Name = house.StreetName });
                for (int i = 1; i < count; i++) {
                    _plan.Markings.Add(new Rect(pocketX - 5.5f, start + i * SideCarPlace - 0.6f, 11f, LineWidth));
                }

                _pockets[house] = Enumerable.Range(0, count).Select(i => new Vector2Int(pocketX - 4, start + i * SideCarPlace + 1)).ToList();
            }

            return roads;
        }

        // Сквозь карман на стоянку проложили въезд: мест на нём больше нет
        public void ClearPockets(RectInt lane) {
            Vector2Int car = new(CarPlace - 1, SideCarPlace - 2);
            foreach (List<Vector2Int> places in _pockets.Values) {
                places.RemoveAll(p => new RectInt(p, car).Overlaps(lane));
            }

            _plan.Markings.RemoveAll(m => m.xMax > lane.xMin && m.xMin < lane.xMax && m.yMax > lane.yMin && m.yMin < lane.yMax && !_plan.Lots.Any(l => l.Contains(Vector2Int.FloorToInt(m.center))));
        }

        // Стоят не вплотную и не все места заняты
        public void AddCars(PlacedHouse house) {
            if (!_pockets.TryGetValue(house, out List<Vector2Int> places)) {
                return;
            }

            // За крышей остановки или ларька место пустует: машина торчала бы из неё
            Vector2Int car = new(FurnitureShapes.Get(FurnitureType.CarSedan).Width + 1, Mathf.CeilToInt(FurnitureShapes.Get(FurnitureType.CarSedan).Height));
            places = places.Where(p => !_plan.IsTouchingPavilion(new RectInt(p, car))).ToList();
            if (places.Count == 0) {
                return;
            }

            int always = _random.Next(places.Count);
            FurniturePlan previous = null;
            for (int i = 0; i < places.Count; i++) {
                if (i == always || _random.Chance(CarChance)) {
                    // Слева от проезда вправо не сдвигаются: нос торчал бы на проезжей части
                    int shift = house.Plan.Entrances == Side.West ? 0 : _random.Range(0, 1);
                    previous = CityCars.CreateAcross(_random, places[i] + Vector2Int.right * shift, previous);
                    previous.IsMirrored = _random.Chance(0.4f);
                    _plan.AddObject(previous);
                }
            }
        }

        // В заднем ряду высокое и лавочка лицом к песочнице, в переднем низкое: оно ничего не закрывает
        public void AddPlayground(PlacedHouse house) {
            // Площадка одна на несколько домов
            const float sharedDistance = 140f;
            if (_plan.Playgrounds.Any(p => (p.center - house.Area.center).magnitude < sharedDistance)) {
                return;
            }

            // Дети играют внутри двора, а не за проездом
            RoadLine court = FindCourt(house.Plan.IsEndOn ? new Vector2(GetSideDriveX(house), house.Area.center.y) : new Vector2(house.Area.center.x, house.Area.yMin - DriveDistance))?.road;
            _court = court?.CourtGround ?? default;
            FurnitureType[] tall = { FurnitureType.Swing, FurnitureType.Slide, FurnitureType.ClimbingArch };
            // Соседние большие площадки разные: на одной городок вместо горки, на другой рукоход вместо дуги
            FurnitureType? last = _plan.Objects.Where(o => o.Type is FurnitureType.PlayTown or FurnitureType.Climber).OrderBy(o => (o.Position - house.Area.center).sqrMagnitude).Select(o => (FurnitureType?)o.Type).FirstOrDefault();
            bool isTown = last == null ? _random.Chance(0.5f) : last == FurnitureType.Climber;
            foreach (Vector2Int size in new[] { BigPlayground, SmallPlayground }) {
                if (FindPlayground(house, size) is not { } place || _plan.Playgrounds.Any(p => (p.center - place.center).magnitude < sharedDistance)) {
                    continue;
                }

                _plan.Playgrounds.Add(place);
                SurfaceKind surface = new SurfacePicker(_random, _plan).AddPlayground(GetSurface(place));
                bool isBig = size == BigPlayground, isMirrored = _random.Chance(0.5f);
                int x = 0, back = FrontRowDepth, entrance = 0;
                List<Vector2> walked = new();
                List<FurnitureType> row;
                string order;
                // В соседних дворах порядок разный
                do {
                    row = tall.Select(t => !isBig ? t : isTown && t == FurnitureType.Slide ? FurnitureType.PlayTown : !isTown && t == FurnitureType.ClimbingArch ? FurnitureType.Climber : t).OrderBy(_ => _random.Next()).Take(isBig ? 3 : 2).ToList();
                    order = string.Join(" ", isMirrored ? Enumerable.Reverse(row) : row);
                } while (_orders.Contains(order) && _orders.Count < MaxOrders);

                _orders.Add(order);
                int bench = isBig ? _random.Range(0, 1) : 0;
                for (int i = 0; i < row.Count; i++) {
                    int width = FurnitureShapes.Get(row[i]).Width, y = back + _random.Range(0, 1);
                    FurniturePlan item = Add(place, row[i], x, y, isMirrored);
                    item.IsMirrored = row[i] is FurnitureType.Slide or FurnitureType.PlayTown or FurnitureType.Climber && _random.Chance(0.5f);
                    item.View = row[i] is FurnitureType.PlayTown or FurnitureType.Climber ? _random.Next(TownViews) : 0;
                    if (surface == SurfaceKind.BlueWithIslands) {
                        // Синее на синем сливается: у городка синий рисунок первый, у рукохода второй
                        item.View = row[i] == FurnitureType.PlayTown ? 1 : 0;
                    }

                    walked.Add(new Vector2(GetX(place, x + width / 2f - 0.5f, isMirrored), place.yMin + back - 1.6f + _random.Range(-0.5f, 0.3f)));
                    x += width;
                    if (i == row.Count - 1) {
                        break;
                    }

                    if (i == bench) {
                        Add(place, FurnitureType.Bench, x + 1, back + 1, isMirrored);
                        x += BenchGap;
                    } else {
                        entrance = x + 1;
                        x += PlaygroundGap;
                    }
                }

                int shift = _random.Range(isBig ? -6 : -3, isBig ? 6 : 3);
                Add(place, FurnitureType.Sandbox, size.x / 2 - 2 + shift, _random.Range(0, 1), isMirrored);
                walked = walked.OrderBy(p => p.x).ToList();
                if (house.Plan.IsEndOn) {
                    AddSideEntrance(place, GetOutside(house), walked);
                    return;
                }

                // На маленькой площадке входят с краю
                AddEntrance(place, Mathf.RoundToInt(GetX(place, isBig ? entrance : -1, isMirrored)));
                return;
            }
        }

        private static float GetX(RectInt place, float x, bool isMirrored) => isMirrored ? place.xMax - 1 - x : place.xMin + x;

        private FurniturePlan Add(RectInt place, FurnitureType type, int x, int y, bool isMirrored) {
            int left = isMirrored ? place.xMax - x - FurnitureShapes.Get(type).Width : place.xMin + x;
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(left, place.yMin + y) };
            _plan.AddObject(item);
            return item;
        }

        // От проезда или дорожки сверху до площадки, в обход стоящих машин
        private void AddEntrance(RectInt place, int x) {
            // Дорожка упирается в дальний бортик, а не идёт вдоль края площадки
            const int toCorner = 3;
            x = Mathf.Clamp(x, place.xMin + toCorner, place.xMax - 1 - toCorner);
            int top = place.yMin + FrontRowDepth;
            while ((top < place.yMax || _plan.IsFree(new Vector2Int(x, top))) && top < place.yMax + MaxPlaygroundDistance) {
                top++;
            }

            if (!_plan.RoadCells.Contains(new Vector2Int(x, top))) {
                return;
            }

            List<FurniturePlan> cars = _plan.Objects.Where(o => CityCars.IsCar(o.Type) && Mathf.Abs(o.Position.y - top) < 6).ToList();
            int end = Enumerable.Range(x - 8, 17).OrderBy(c => Mathf.Abs(c - x))
                .Where(c => !cars.Any(o => c > o.Footprint.xMin - 2 && c < o.Footprint.xMax + 1) && Enumerable.Range(c - 2, 5).All(n => _plan.RoadCells.Contains(new Vector2Int(n, top))))
                .Append(x).First();
            AddTrail(new List<Vector2> { new(end, top + 0.5f), new(x, place.yMax + 0.5f), new(x, place.yMax - 2f) });
        }

        // От проезда сбоку, между стоящими машинами
        private void AddSideEntrance(RectInt place, int outside, List<Vector2> walked) {
            Vector2 inside = outside < 0 ? walked[^1] : walked[0];
            int edge = outside < 0 ? place.xMax : place.xMin - 1;
            List<FurniturePlan> cars = _plan.Objects.Where(o => CityCars.IsCar(o.Type)).ToList();
            foreach (int y in Enumerable.Range(place.yMin - 6, place.height + 14).OrderBy(y => Mathf.Abs(y - inside.y))) {
                int x = edge;
                while (Mathf.Abs(x - edge) < MaxPlaygroundDistance && _plan.IsFree(new RectInt(x, y - 1, 1, 3))) {
                    x -= outside;
                }

                bool isDrive = Enumerable.Range(y - 2, 5).All(n => _plan.RoadCells.Contains(new Vector2Int(x, n)));
                if (isDrive && !cars.Any(c => Mathf.Abs(c.Footprint.center.x - x) < CarPlace && y > c.Footprint.yMin - 2 && y < c.Footprint.yMax + 1)) {
                    AddTrail(new List<Vector2> { new(x - outside * 0.5f, y), new(Mathf.Lerp(x, edge, 0.6f), Mathf.Lerp(y, inside.y, 0.3f)), new(edge, Mathf.Lerp(y, inside.y, 0.8f)), inside });
                    return;
                }
            }
        }

        private void AddTrail(List<Vector2> points) {
            _plan.AddTrail(points, TrailLine.Narrow, true);
            for (int i = 1; i < points.Count; i++) {
                int steps = Mathf.CeilToInt(Vector2.Distance(points[i - 1], points[i]) * 2f);
                for (int step = 0; step <= steps; step++) {
                    Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(points[i - 1], points[i], step / (float)Mathf.Max(1, steps)));
                    _plan.Paths.UnionWith(new RectInt(cell - Vector2Int.one, Vector2Int.one * 3).GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
                }
            }
        }

        private RectInt? FindPlayground(PlacedHouse house, Vector2Int size) {
            if (house.Plan.IsEndOn) {
                return FindSidePlayground(house, size);
            }

            int top = house.Area.yMin - DriveDistance - (_pockets.ContainsKey(house) ? PocketShift + 5 : HalfDrive) - size.y;
            for (int y = top; y > top - MaxPlaygroundDistance; y -= 2) {
                List<int> places = Enumerable.Range(house.Area.xMin, house.Area.width - size.x + 1).Where(x => IsPlaygroundFree(new RectInt(x, y, size.x, size.y))).ToList();
                if (places.Count > 0) {
                    return new RectInt(_random.Pick(places), y, size.x, size.y);
                }
            }

            return null;
        }

        private RectInt? FindSidePlayground(PlacedHouse house, Vector2Int size) {
            int outside = GetOutside(house), near = GetSideDriveX(house) + outside * (_pockets.ContainsKey(house) ? SidePocketShift + 9 : HalfDrive + 1);
            for (int distance = 0; distance < MaxPlaygroundDistance; distance += 2) {
                int x = outside < 0 ? near - distance - size.x : near + distance;
                List<int> places = Enumerable.Range(house.Area.yMin, house.Area.height - size.y + 1).Where(y => IsPlaygroundFree(new RectInt(x, y, size.x, size.y))).ToList();
                if (places.Count > 0) {
                    return new RectInt(x, _random.Pick(places), size.x, size.y);
                }
            }

            return null;
        }

        private static RectInt GetSurface(RectInt playground) => new(playground.xMin - 1, playground.yMin - 1, playground.width + 2, playground.height + 1);

        private bool IsPlaygroundFree(RectInt area) {
            RectInt wide = new(area.position - Vector2Int.one, area.size + Vector2Int.one * 2);
            bool isInside = _court.width == 0 || _court.Contains(area.min) && _court.Contains(area.max - Vector2Int.one);
            // Дети не играют у самой улицы и под стеной гаражей
            const float toStreet = 12f;
            const int toSheds = 6;
            RectInt around = new(area.position - Vector2Int.one * toSheds, area.size + Vector2Int.one * (2 * toSheds));
            if (_plan.Houses.Any(h => h.Plan.IsUtility && h.Drawn.Overlaps(around)) || _plan.Roads.Any(r => r.IsStreet && new[] { area.min, area.max, new Vector2(area.xMin, area.yMax), new Vector2(area.xMax, area.yMin), area.center }.Any(p => CityCurve.GetNearest(r.Points, p).distance < r.Reach + toStreet))) {
                return false;
            }

            return isInside && !_plan.Houses.Any(h => h.Plot.Overlaps(wide) || h.Drawn.Overlaps(wide)) && !_plan.IsNearRoad(GetSurface(area)) && _plan.IsFree(wide) && !_plan.IsNearTrail(GetSurface(area));
        }

        private bool IsClear(RectInt area) {
            return area.xMin >= _plan.Area.xMin && area.xMax <= _plan.Area.xMax && area.yMin >= _plan.Area.yMin && !_plan.Houses.Any(h => h.Drawn.Overlaps(area) || h.Grounds.Overlaps(area)) &&
                   !area.GetCells().Any(_plan.RoadCells.Contains);
        }

        // Вдоль дома и дальше самым коротким путём: прямо или за угол дома. У дома торцом к нам «вдоль» — это вглубь
        // Подъезд к гаражам, школе или детскому саду от ближайшей улицы или проезда
        public List<Vector2> FindLane(PlacedHouse house, int y) {
            _owner = house;
            List<Vector2> lane = FindDrive(house.Area.xMin, house.Area.xMax, y, false, MaxLane, false);
            _owner = null;
            return lane;
        }

        private List<Vector2> FindDrive(int min, int max, int across, bool isVertical, int maxExit = MaxExit, bool canBeThrough = true) {
            Vector2 At(Vector2 point) => isVertical ? new Vector2(point.y, point.x) : point;
            List<List<Vector2>> found = new(), shortest = new();
            foreach (int side in new[] { -1, 1 }) {
                found.Clear();
                Vector2 far = At(new Vector2(side < 0 ? max - 5 : min + 4, across)), along = new(side < 0 ? min - 8 : max + 7, across);
                Vector2Int corner = Vector2Int.RoundToInt(At(along));
                if (FindExit(corner, Vector2Int.RoundToInt(At(new Vector2(side, 0))), maxExit) is { } straight) {
                    found.Add(new List<Vector2> { far, straight });
                }

                foreach (int turn in new[] { -1, 1 }) {
                    if (_plan.Area.Contains(corner) && FindExit(corner, Vector2Int.RoundToInt(At(new Vector2(0, turn))), maxExit) is { } end) {
                        found.Add(new List<Vector2> { far }.Concat(GetTurn(along, side, turn).Select(At)).Append(end).ToList());
                    }
                }

                if (found.Count > 0) {
                    shortest.Add(found.OrderBy(CityCurve.GetLength).First());
                }
            }

            // Насквозь: от выезда за одним углом дома до выезда за другим
            if (canBeThrough && shortest.Count == 2 && _random.Chance(ThroughChance)) {
                return Enumerable.Reverse(shortest[0].Skip(1)).Concat(shortest[1].Skip(1)).ToList();
            }

            return shortest.OrderBy(CityCurve.GetLength).FirstOrDefault();
        }

        // Четверть круга, по которой проезд сворачивает за угол дома
        private static IEnumerable<Vector2> GetTurn(Vector2 corner, int side, int turn) {
            const float radius = 7f;
            const int parts = 8;
            for (int i = 0; i <= parts; i++) {
                float angle = Mathf.PI / 2f * i / parts;
                yield return corner + new Vector2(-side * radius * (1f - Mathf.Sin(angle)), turn * radius * (1f - Mathf.Cos(angle)));
            }
        }

        // Проезд бок о бок с улицей не строят
        private static bool IsAlongside(RoadLine road, Vector2 point, Vector2 step) {
            const float verge = 8f, parallel = 0.8f;
            (float distance, float along) = CityCurve.GetNearest(road.Points, point);
            return distance < road.Reach + HalfDrive + verge && Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(road.Points, along).direction, step)) > parallel;
        }

        private Vector2? FindExit(Vector2Int from, Vector2Int step, int maxExit) {
            const float overlap = 1.5f, toPocket = 6f;
            bool isLane = maxExit == MaxLane;
            for (int i = 0; i < maxExit; i++) {
                Vector2Int cell = from + step * i;
                if (!_plan.Area.Contains(cell)) {
                    return cell + step * OutsideMap;
                }

                if (_plan.Houses.Any(h => h != _owner && h.Grounds.Contains(cell))) {
                    return null;
                }

                if (_plan.Houses.Any(h => h.Drawn.Overlaps(new RectInt(cell - Vector2Int.one * HalfDrive, Vector2Int.one * (HalfDrive * 2))))) {
                    return null;
                }

                if (_plan.Roads.Any(r => IsAlongside(r, cell, step))) {
                    return null;
                }

                foreach (RoadLine road in _plan.Roads) {
                    // На улицу выезжают до её середины, а грунтовку асфальт только касается. И грунтовка кончается у ближнего края проезда
                    float reach = !road.IsPaved ? DirtRutsWidth + DriveWidth / 2f : isLane && road.IsDrive ? road.Width / 2f - overlap : 1f;
                    if (CityCurve.GetNearest(road.Points, cell).distance <= reach) {
                        return i > HalfDrive && !(isLane && _plan.Roads.Any(r => r.IsPocket && CityCurve.GetNearest(r.Points, cell).distance < r.Width / 2f + toPocket)) ? cell : null;
                    }
                }
            }

            return null;
        }
    }
}
