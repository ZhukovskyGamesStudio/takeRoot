using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Что стоит в квартале между домами: проезды замыкаются в кольца или кончаются стоянкой, стоянки стоят у домов, пустоты заняты магазинами, скверами и гущей деревьев
    public class CityLotPlanner {
        private const GroundFlags Solid = GroundFlags.Building | GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Reserved;
        private const GroundFlags Blockers = Solid | GroundFlags.Street;
        private const float DriveWidth = 6f, ToFacade = 6f;

        // Ближе этого конец проезда уже на другой дороге
        private const float Joined = 2.5f;

        // Проезд посередине, по сторонам от него машины
        private static readonly Vector2Int Lot = new(17, 17);

        // Под нижним краем проезда у подъездов уже стоят машины кармана
        private const int LotGapBelow = 8, LotGapAbove = 5, ToHouse = 3;
        private const float LotsPerHectare = 0.8f, LotDistance = 34f, MaxToHouse = 40f;

        public static readonly Vector2Int ShopSize = new(12, 10);
        private const float ShopDistance = 120f, GardenDistance = 260f;

        // Гаражи одним рядом, перед воротами общий проезд
        private const int GarageDepth = 6, Box = 4;
        private const float RowsPerHectare = 1f, RowDistance = 48f;
        private static readonly Vector2Int BoothSize = new(6, 6);
        private const float BoothDistance = 75f;

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityRegion _region;
        private readonly List<CityDrive> _drives;
        // Дороги рядом с кварталом и все дороги города
        private readonly CityRoadMap _roads, _all;
        private readonly List<List<Vector2>> _near = new();
        private readonly List<RectInt> _houses, _lots = new();

        public CityLotPlanner(Random random, CityPlan plan, CityRegion region, List<CityDrive> drives) {
            const float reach = 60f;
            _random = random;
            _plan = plan;
            _region = region;
            _drives = drives;
            _all = new CityRoadMap(plan);
            _roads = new CityRoadMap(plan.Area);
            foreach (List<Vector2> road in plan.Streets.Select(s => s.Points).Concat(plan.Drives.Select(d => d.Points)).Where(p => IsNear(p, reach))) {
                _roads.Add(road);
            }

            // Верхние этажи нарисованы поверх земли за домом: там ничего не видно
            _houses = plan.Buildings.Where(b => b.Kind != BuildingKind.Parking && IsNear(b.Area)).Select(b => new RectInt(b.Area.position, b.Area.size + Vector2Int.up * (CityCells.IsApartments(b) ? CityCells.GetOverhang(b.Storeys) : 0))).ToList();
        }

        private bool IsNear(List<Vector2> points, float reach) {
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(points);
            return min.x < _region.Max.x + reach && max.x > _region.Min.x - reach && min.y < _region.Max.y + reach && max.y > _region.Min.y - reach;
        }

        private bool IsNear(RectInt area) => area.xMin < _region.Max.x && area.xMax > _region.Min.x && area.yMin < _region.Max.y && area.yMax > _region.Min.y;

        public void Fill() {
            foreach (CityDrive drive in _drives) {
                MergeExit(drive);
                drive.Points.Reverse();
                MergeExit(drive);
            }

            ConnectLoose();
            foreach (CityDrive drive in _drives) {
                FinishDrive(drive);
                drive.Points.Reverse();
                FinishDrive(drive);
            }

            AddLots();
            AddShops();
            AddBooths();
            AddGarages();
            AddGreens();
        }

        // Выезд у самого перекрёстка или бок о бок с чужим не нужен, если проезд без последнего поворота сразу попадает на другую дорогу
        private void MergeExit(CityDrive drive) {
            const float reach = 40f, minLeg = 5f, arc = 3.5f, atFacade = 4f;
            List<Vector2> points = drive.Points;
            Vector2 end = points[^1], way = (end - points[^2]).normalized;
            float leg = (end - points[^2]).magnitude;
            if (points.Count < 3 || leg < minLeg || !_plan.Streets.Any(s => CityCurve.IsNear(s.Points, end, Joined)) || !_all.IsNearJunction(end) || HasHouseBeside(points[^2], end)) {
                return;
            }

            // Поворот нарисован короткими отрезками: ищем, где он начался
            int corner = points.Count - 2;
            while (corner > 1 && Vector2.Distance(points[corner], points[corner - 1]) < arc) {
                corner--;
            }

            Vector2 along = (points[corner] - points[corner - 1]).normalized;
            if (Mathf.Abs(Vector2.Dot(along, way)) > 0.1f || FindRoad(points[corner], along, points, reach, null, atFacade) is not { } found || _plan.Streets.Any(s => CityCurve.IsNear(s.Points, found, Joined)) && _all.IsNearJunction(found)) {
                return;
            }

            points.RemoveRange(corner + 1, points.Count - corner - 1);
            points.Add(found);
            _roads.Add(points);
            _all.Add(points);
            _plan.Ground.DrawLine(new List<Vector2> { points[corner], found }, DriveWidth, GroundFlags.Street);
        }

        // Проезд нужен подъездам этого дома
        private bool HasHouseBeside(Vector2 from, Vector2 to) {
            const int near = 5, far = 11, step = 3;
            Vector2 way = (to - from).normalized, aside = Vector2.Perpendicular(way);
            for (float along = 0f; along < (to - from).magnitude; along += step) {
                for (int i = near; i <= far; i += step) {
                    if (_plan.Ground.Has(from + way * along + aside * i, GroundFlags.Building) || _plan.Ground.Has(from + way * along - aside * i, GroundFlags.Building)) {
                        return true;
                    }
                }
            }

            return false;
        }

        // Двор, из которого проезду не хватило прямого выезда, соединяется с ближайшей улицей вбок
        private void ConnectLoose() {
            const float maxLength = 130f, step = 4f;
            HashSet<List<Vector2>> reached = _roads.Roads.Where(r => _drives.All(d => d.Points != r)).ToHashSet();
            for (bool isFound = true; isFound;) {
                isFound = false;
                foreach (List<Vector2> drive in _drives.Select(d => d.Points).Where(d => !reached.Contains(d))) {
                    if (reached.Any(r => IsJoined(drive, r) || IsJoined(r, drive))) {
                        isFound |= reached.Add(drive);
                    }
                }
            }

            foreach (List<Vector2> drive in _drives.Select(d => d.Points).Where(d => !reached.Contains(d)).ToList()) {
                (Vector2 from, Vector2 to)? best = null;
                CityWalk walk = new(drive);
                float length = walk.Length, bestLength = maxLength;
                for (float along = 0f; along <= length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    if (Mathf.Min(Mathf.Abs(direction.x), Mathf.Abs(direction.y)) > 0.05f) {
                        continue;
                    }

                    foreach (Vector2 way in new[] { Vector2.Perpendicular(direction), -Vector2.Perpendicular(direction), direction, -direction }) {
                        if (FindRoad(point, way, drive, bestLength, reached) is { } found) {
                            best = (point, found);
                            bestLength = (found - point).magnitude;
                        }
                    }
                }

                reached.Add(drive);
                if (best is { } exit) {
                    CityDrive lane = new() { Points = new List<Vector2> { exit.from, exit.to } };
                    _plan.Drives.Add(lane);
                    _roads.Add(lane.Points);
                    _all.Add(lane.Points);
                    reached.Add(lane.Points);
                    _plan.Ground.DrawLine(lane.Points, DriveWidth, GroundFlags.Street);
                }
            }
        }

        private static bool IsJoined(List<Vector2> line, List<Vector2> to) => CityCurve.IsNear(to, line[0], Joined) || CityCurve.IsNear(to, line[^1], Joined);

        // Проезд идёт дальше до ближайшей дороги, иначе кончается стоянкой, а в тесном месте площадкой для разворота
        private void FinishDrive(CityDrive drive) {
            const float maxLoop = 75f, turnaround = 6f, oneSided = 1.5f, wall = 5.4f, maxTurnBack = 32f, backStep = 4f;
            const int atLot = 10;
            List<Vector2> points = drive.Points;
            Vector2 end = points[^1], way = (end - points[^2]).normalized;
            if (!_plan.Ground.Contains(end) || _roads.IsNear(end, Joined, points)) {
                return;
            }

            way = Mathf.Abs(way.x) > Mathf.Abs(way.y) ? new Vector2(Mathf.Sign(way.x), 0f) : new Vector2(0f, Mathf.Sign(way.y));
            if (FindLoop(end, way, points, maxLoop) is { } loop) {
                points.AddRange(loop);
                _roads.Add(points);
                _all.Add(points);
                _plan.Ground.DrawLine(loop.Prepend(end).ToList(), DriveWidth, GroundFlags.Street);
                return;
            }

            if (_lots.Any(l => Expand(l, atLot).Contains(Vector2Int.FloorToInt(end))) || TryAddLotAtEnd(end, way)) {
                return;
            }

            // Площадка не упирается торцом в стену. Вплотную к дому она только с одной стороны
            Vector2 aside = Vector2.Perpendicular(way) * turnaround;
            // Впереди тесно — разворот чуть раньше конца
            for (float back = 0f; back <= Mathf.Min(maxTurnBack, (end - points[^2]).magnitude * 0.7f); back += backStep) {
                Vector2 center = end - way * back;
                if (IsBehindHouse(center)) {
                    continue;
                }

                foreach ((Vector2 from, Vector2 to) in new[] { (-aside, aside), (Vector2.zero, aside * oneSided), (Vector2.zero, -aside * oneSided) }) {
                    Vector2 margin = (to - from).normalized * wall, start = from == Vector2.zero ? margin : from - margin;
                    if (IsInOneCell(center + from, center + to, way) && !IsBehindHouse(center + to) && IsPassable(center + start, center + to + margin)) {
                        // За разворотом проезду делать нечего, если там нет подъездов
                        if (back > 0f && !HasHouseBeside(center, end)) {
                            points[^1] = center;
                        }

                        CityDrive turn = new() { Points = new List<Vector2> { center + from, center + to } };
                        _plan.Drives.Add(turn);
                        _all.Add(turn.Points);
                        _plan.Ground.DrawLine(turn.Points, DriveWidth, GroundFlags.Street);
                        return;
                    }
                }
            }
        }

        // Разрезанный границей клетки разворот выглядел бы обрубком дороги
        private static bool IsInOneCell(Vector2 from, Vector2 to, Vector2 way) {
            const float edge = 4f;
            Vector2 side = (to - from).normalized * edge, back = way * edge;
            Vector2Int cell = CityCells.GetCell(from - side - back);
            return new[] { from - side + back, to + side - back, to + side + back }.All(p => CityCells.GetCell(p) == cell);
        }

        // Верхние этажи нарисованы выше дома и закрывают землю за ним
        private bool IsBehindHouse(Vector2 point) {
            const float edge = 2f;
            return _plan.Buildings.Any(b => point.x > b.Area.xMin - edge && point.x < b.Area.xMax + edge && point.y > b.Area.yMin && point.y < b.Area.yMax + CityCells.GetOverhang(b.Storeys) + edge);
        }

        // Самый короткий путь до другой дороги: прямо или свернув один раз
        private List<Vector2> FindLoop(Vector2 end, Vector2 way, List<Vector2> own, float maxLength) {
            const int maxAhead = 20, step = 4;
            List<Vector2> best = null;
            float bestLength = maxLength;
            if (FindRoad(end, way, own, maxLength) is { } straight && !_all.IsNearJunction(straight)) {
                (best, bestLength) = (new List<Vector2> { straight }, (straight - end).magnitude);
            }

            for (int ahead = 0; ahead <= maxAhead; ahead += step) {
                Vector2 corner = end + way * ahead;
                if (ahead > 0 && !IsPassable(end, corner)) {
                    break;
                }

                foreach (Vector2 turn in new[] { Vector2.Perpendicular(way), -Vector2.Perpendicular(way) }) {
                    if (ahead < bestLength && FindRoad(corner, turn, own, bestLength - ahead) is { } found && ahead + (found - corner).magnitude < bestLength && !_all.IsNearJunction(found)) {
                        best = ahead > 0 ? new List<Vector2> { corner, found } : new List<Vector2> { found };
                        bestLength = ahead + (found - corner).magnitude;
                    }
                }
            }

            return best;
        }

        private Vector2? FindRoad(Vector2 from, Vector2 step, List<Vector2> own, float maxLength, HashSet<List<Vector2>> targets = null, float toFacade = ToFacade) {
            const float near = 0.8f, alongside = 9f, minLength = 6f, parallel = 0.8f, maxJog = 4f, jogLength = 6f;
            for (float i = 1f; i <= maxLength; i++) {
                Vector2 point = from + step * i;
                // Свой же проезд рядом: вышла бы петля вокруг пустого места
                if (!IsPassable(point - step, point, toFacade) || i > minLength && CityCurve.IsNear(own, point, 1f)) {
                    return null;
                }

                _roads.Find(point, alongside, own, _near);
                foreach (List<Vector2> road in _near) {
                    (float distance, float along) = CityCurve.GetNearest(road, point);
                    bool isAlong = Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(road, along).direction, step)) > parallel;
                    Vector2 nearest = CityCurve.GetPoint(road, along).point;
                    float aside = Mathf.Abs(Vector2.Dot(nearest - point, Vector2.Perpendicular(step)));
                    if (isAlong && aside < maxJog && Vector2.Dot(nearest - point, step) > 0f) {
                        // Чужой проезд начинается впереди и идёт туда же: до его конца доходят чуть наискосок
                        if (distance < jogLength && targets?.Contains(road) != false && IsPassable(point, nearest)) {
                            return nearest;
                        }

                        continue;
                    }

                    if (distance < near) {
                        return isAlong || targets?.Contains(road) == false ? null : point;
                    }

                    // Бок о бок с другой дорогой не строят
                    if (isAlong && i > minLength) {
                        return null;
                    }
                }
            }

            return null;
        }

        private bool IsPassable(Vector2 from, Vector2 to, float toFacade = ToFacade) {
            Vector2 aside = Vector2.Perpendicular((to - from).normalized) * toFacade;
            int steps = Mathf.CeilToInt((to - from).magnitude);
            for (int i = 0; i <= steps; i++) {
                Vector2 point = Vector2.Lerp(from, to, i / (float)Mathf.Max(1, steps));
                if (_plan.Ground.Has(point, Solid) || _plan.Ground.Has(point + aside, Solid) || _plan.Ground.Has(point - aside, Solid)) {
                    return false;
                }
            }

            return true;
        }

        // Въезд на стоянку нарисован только сверху или снизу
        private bool TryAddLotAtEnd(Vector2 end, Vector2 way) {
            const int maxBack = 20, step = 4, before = 5;
            List<RectInt> places = new();
            if (way.x == 0f) {
                places.Add(GetLot(end.x, way.y > 0f ? end.y + before : end.y - before - Lot.y));
            } else {
                for (int back = 0; back <= maxBack; back += step) {
                    places.Add(GetLot(end.x - way.x * back, end.y + LotGapAbove));
                    places.Add(GetLot(end.x - way.x * back, end.y - LotGapBelow - Lot.y));
                }
            }

            foreach (RectInt place in places.Where(IsLotFree)) {
                AddLot(place);
                return true;
            }

            return false;
        }

        private static RectInt GetLot(float x, float yMin) => new(Mathf.RoundToInt(x - Lot.x / 2f), Mathf.RoundToInt(yMin), Lot.x, Lot.y);

        // Край самой стоянки может касаться клеток проезда, к которому она примыкает
        private bool IsLotFree(RectInt place) {
            const int joint = 2;
            RectInt inner = new(place.xMin, place.yMin + joint, place.width, place.height - 2 * joint);
            return CityCells.IsInOneCell(Expand(place, joint)) && _plan.Ground.IsFree(inner, Blockers, _region.Id) && _plan.Ground.IsFree(Expand(place, ToHouse), Solid) && !_houses.Any(h => h.Overlaps(Expand(place, 1)));
        }

        private void AddLot(RectInt place) {
            _lots.Add(place);
            _plan.Buildings.Add(new CityBuilding { Kind = BuildingKind.Parking, Area = place });
            _plan.Ground.DrawRect(place, GroundFlags.Building);
        }

        // Рядом с проездами у домов, а не посреди газона
        private void AddLots() {
            const float step = 5f, flat = 0.99f, scatter = 25f, probe = 12f;
            List<(RectInt area, Vector2? exit)> places = new();
            foreach ((List<Vector2> road, float width) street in _plan.Streets.Select(s => (s.Points, s.Width)).Where(s => _roads.Contains(s.Points)).Concat(_plan.Drives.Select(d => (d.Points, 0f)).Where(d => _roads.Contains(d.Points)))) {
                CityWalk walk = new(street.road);
                for (float along = step; along < walk.Length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    if (Mathf.Abs(direction.x) < flat || _plan.Ground.GetRegion(point + Vector2.up * probe) != _region.Id && _plan.Ground.GetRegion(point + Vector2.down * probe) != _region.Id) {
                        continue;
                    }

                    int verge = Mathf.CeilToInt(street.width / 2f);
                    Vector2? exit = street.width > 0f ? point : null;
                    places.Add((GetLot(point.x, point.y + Mathf.Max(LotGapAbove, verge + 1) + 1), exit));
                    places.Add((GetLot(point.x, point.y - Mathf.Max(LotGapBelow, verge + 1) - 1 - Lot.y), exit));
                }
            }

            int left = Mathf.RoundToInt(_region.Hectares * LotsPerHectare) - _lots.Count;
            foreach ((RectInt place, Vector2? exit, float distance) in places.Select(p => (place: p.area, p.exit, distance: GetDistanceToHouse(p.area))).Where(p => p.distance < MaxToHouse).OrderBy(p => p.distance + _random.Range(0f, scatter))) {
                if (left <= 0) {
                    return;
                }

                if (_lots.All(l => Vector2.Distance(l.center, place.center) > LotDistance) && IsLotFree(place) && (exit is not { } point || !_all.IsNearJunction(point))) {
                    AddLot(place);
                    left--;
                }
            }
        }

        private float GetDistanceToHouse(RectInt place) {
            float best = float.MaxValue;
            foreach (RectInt house in _houses) {
                float x = Mathf.Max(0f, Mathf.Max(house.xMin - place.xMax, place.xMin - house.xMax)), y = Mathf.Max(0f, Mathf.Max(house.yMin - place.yMax, place.yMin - house.yMax));
                best = Mathf.Min(best, x + y);
            }

            return best;
        }

        // Магазинчик лицом к улице, у самого тротуара
        private void AddShops() {
            const int toWalk = 7, side = 3, behind = 4;
            foreach (Vector2 point in GetPlacesAbove(_plan.Streets.Where(s => s.Kind != StreetKind.Main).Select(s => (s.Points, s.Width)))) {
                RectInt shop = new(Mathf.RoundToInt(point.x) - ShopSize.x / 2, Mathf.CeilToInt(point.y) + toWalk, ShopSize.x, ShopSize.y);
                if (IsSpotFree(shop, side, behind, 1) && !_plan.Buildings.Any(b => b.Kind is BuildingKind.Shop or BuildingKind.Supermarket && Vector2.Distance(b.Area.center, shop.center) < ShopDistance)) {
                    _plan.Buildings.Add(new CityBuilding { Kind = BuildingKind.Shop, Area = shop, Name = "Продукты" });
                    TakeSpot(shop);
                }
            }
        }

        // Одна будка питает весь двор, электрики подъезжают к самым дверям
        private void AddBooths() {
            const int toDrive = 3, side = 3;
            foreach (Vector2 point in GetPlacesAbove(_plan.Drives.Select(d => (d.Points, DriveWidth)))) {
                RectInt booth = new(Mathf.RoundToInt(point.x) - BoothSize.x / 2, Mathf.CeilToInt(point.y) + toDrive, BoothSize.x, BoothSize.y);
                if (IsSpotFree(booth, side, side, 0) && !_plan.Buildings.Any(b => b.Kind == BuildingKind.Transformer && Vector2.Distance(b.Area.center, booth.center) < BoothDistance)) {
                    _plan.Buildings.Add(new CityBuilding { Kind = BuildingKind.Transformer, Area = booth });
                    TakeSpot(booth);
                }
            }
        }

        // Верхний край дороги там, где она идёт ровно поперёк. Вперемешку
        private List<Vector2> GetPlacesAbove(IEnumerable<(List<Vector2> points, float width)> roads) {
            const float step = 6f, flat = 0.98f, probe = 12f;
            List<Vector2> places = new();
            foreach ((List<Vector2> points, float width) in roads.Where(r => _roads.Contains(r.points))) {
                CityWalk walk = new(points);
                for (float along = step; along < walk.Length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    if (Mathf.Abs(direction.x) > flat && _plan.Ground.GetRegion(point + Vector2.up * probe) == _region.Id) {
                        places.Add(point + Vector2.up * width / 2f);
                    }
                }
            }

            return places.OrderBy(_ => _random.Next()).ToList();
        }

        private bool IsSpotFree(RectInt spot, int side, int behind, int below) {
            RectInt wide = new(spot.xMin - side, spot.yMin - below, spot.width + 2 * side, spot.height + below + behind);
            // Сначала середина: занятых мест много, и большинство отсеется на ней
            return CityCells.IsInOneCell(wide) && !_plan.Ground.Has(spot.center, Blockers) && _plan.Ground.IsFree(wide, Blockers, _region.Id) && !_houses.Any(h => h.Overlaps(wide)) && !IsAtPorches(wide);
        }

        private void TakeSpot(RectInt spot) {
            _plan.Ground.DrawRect(spot, GroundFlags.Building);
            _houses.Add(new RectInt(spot.position, spot.size + Vector2Int.up * CityCells.GetOverhang(1)));
        }

        // Ряд встаёт в пустоту за домами: подальше от подъездов и поближе к дороге, до которой дотягивается его проезд
        private void AddGarages() {
            const int step = 5, stepAlong = 5, aside = 4, behind = 5, apron = 8, maxTries = 40;
            const float toDrive = 3.6f, maxExit = 45f, toClosed = 7f;
            int[] boxes = { 13, 11, 9, 7, 5 };
            int left = Mathf.Max(1, Mathf.RoundToInt(_region.Hectares * RowsPerHectare)), shortest = boxes[^1] * Box;
            List<RectInt> places = new();
            for (int y = Mathf.FloorToInt(_region.Min.y); y + GarageDepth < _region.Max.y; y += step) {
                for (int x = Mathf.FloorToInt(_region.Min.x); x + shortest < _region.Max.x; x += stepAlong) {
                    if (!IsSpotFree(new RectInt(x, y, shortest, GarageDepth), aside, behind, apron)) {
                        continue;
                    }

                    // Самый длинный ряд, который здесь помещается
                    int count = boxes.First(b => b * Box == shortest || IsSpotFree(new RectInt(x, y, b * Box, GarageDepth), aside, behind, apron));
                    places.Add(new RectInt(x, y, count * Box, GarageDepth));
                }
            }

            List<Vector2> closed = new();
            foreach (RectInt row in places.OrderByDescending(p => p.width).ThenBy(_ => _random.Next())) {
                if (left <= 0 || closed.Count >= maxTries) {
                    return;
                }

                if (_plan.Buildings.Any(b => b.Kind == BuildingKind.Garage && Vector2.Distance(b.Area.center, row.center) < RowDistance) || closed.Any(c => Vector2.Distance(c, row.center) < toClosed) || !IsSpotFree(row, aside, behind, apron)) {
                    continue;
                }

                if (FindGarageDrive(row, row.yMin - toDrive, maxExit) is not { } points) {
                    closed.Add(row.center);
                    continue;
                }

                _plan.Drives.Add(new CityDrive { Points = points });
                _roads.Add(points);
                _all.Add(points);
                _plan.Ground.DrawLine(points, DriveWidth, GroundFlags.Street);
                _plan.Buildings.Add(new CityBuilding { Kind = BuildingKind.Garage, Area = row });
                TakeSpot(row);
                left--;
            }
        }

        // Перед домом подъезды, там гаражам не место
        private bool IsAtPorches(RectInt wide) {
            const int front = 12;
            return _plan.Buildings.Any(b => CityCells.IsApartments(b) && !CityCells.IsEndOn(b) && new RectInt(b.Area.xMin, b.Area.yMin - front, b.Area.width, front).Overlaps(wide));
        }

        // Вдоль всех ворот и до дороги: прямо или свернув за углом ряда. Лучше насквозь
        private List<Vector2> FindGarageDrive(RectInt row, float y, float maxExit) {
            const float beyond = 3f, inset = 2f;
            List<Vector2> own = new() { new(row.xMin, y), new(row.xMax, y) };
            List<Vector2>[] exits = new List<Vector2>[2];
            foreach (int side in new[] { 0, 1 }) {
                Vector2 way = side == 0 ? Vector2.left : Vector2.right, corner = new(side == 0 ? row.xMin - beyond : row.xMax + beyond, y);
                foreach (Vector2 step in new[] { way, Vector2.down, Vector2.up }) {
                    if (FindRoad(corner, step, own, maxExit) is { } found && !_all.IsNearJunction(found) && (exits[side] == null || (found - corner).magnitude < CityCurve.GetLength(exits[side]))) {
                        exits[side] = new List<Vector2> { corner, found };
                    }
                }
            }

            if (exits[0] == null && exits[1] == null) {
                return null;
            }

            List<Vector2> points = new();
            points.AddRange(exits[0] != null ? Enumerable.Reverse(exits[0]) : new[] { new Vector2(row.xMin + inset, y) });
            points.AddRange(exits[1] ?? new List<Vector2> { new(row.xMax - inset, y) });
            return points;
        }

        // От больших пустот к маленьким
        private void AddGreens() {
            const int step = 6, gap = 2;
            Vector2Int[] sizes = { new(56, 40), new(40, 56), new(40, 30), new(30, 40), new(30, 22), new(20, 30), new(20, 16), new(30, 12), new(12, 24) };
            foreach (Vector2Int size in sizes) {
                for (int y = Mathf.FloorToInt(_region.Min.y); y + size.y < _region.Max.y; y += step) {
                    for (int x = Mathf.FloorToInt(_region.Min.x); x + size.x < _region.Max.x; x += step) {
                        RectInt place = new(x, y, size.x, size.y);
                        if (_plan.Ground.IsFree(Expand(place, gap), Blockers, _region.Id) && !_plan.Greens.Any(g => g.Area.Overlaps(place)) && !_houses.Any(h => h.Overlaps(place))) {
                            AddGreen(place);
                        }
                    }
                }
            }
        }

        private void AddGreen(RectInt place) {
            const int shopSpace = 22, gardenSpace = 30;
            if (Mathf.Min(place.width, place.height) >= shopSpace && TryAddShop(place)) {
                return;
            }

            bool isGarden = Mathf.Min(place.width, place.height) >= gardenSpace && CityCells.IsInOneCell(place) && _plan.Greens.All(g => !g.IsGarden || Vector2.Distance(g.Area.center, place.center) > GardenDistance);
            _plan.Greens.Add(new CityGreen { Area = place, IsGarden = isGarden });
        }

        // Магазин стоит лицом к улице, поэтому только над ней
        private bool TryAddShop(RectInt place) {
            const int toStreet = 16, front = 6;
            RectInt shop = new(place.xMin + (place.width - ShopSize.x) / 2, place.yMin + front, ShopSize.x, ShopSize.y);
            bool isAtStreet = Enumerable.Range(1, toStreet).Any(i => _plan.Ground.Has(new Vector2(shop.center.x, place.yMin - i), GroundFlags.Street));
            if (!isAtStreet || !CityCells.IsInOneCell(Expand(shop, front)) || _plan.Buildings.Any(b => b.Kind is BuildingKind.Shop or BuildingKind.Supermarket && Vector2.Distance(b.Area.center, shop.center) < ShopDistance)) {
                return false;
            }

            _plan.Buildings.Add(new CityBuilding { Kind = BuildingKind.Shop, Area = shop, Name = "Продукты" });
            _plan.Ground.DrawRect(shop, GroundFlags.Building);
            int behind = shop.yMax + ToHouse;
            if (place.yMax - behind > ShopSize.y) {
                _plan.Greens.Add(new CityGreen { Area = new RectInt(place.xMin, behind, place.width, place.yMax - behind) });
            }

            return true;
        }

        private static RectInt Expand(RectInt area, int by) => new(area.position - Vector2Int.one * by, area.size + Vector2Int.one * (2 * by));
    }
}
