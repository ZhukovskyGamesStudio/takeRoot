using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Места для машин у дорог: вдоль дворовых проездов ряды карманов, вдоль улиц заездные карманы на месте газона
    public class ParkingPlanner {
        // Машина к нам передом или задом, машина боком. Вместе с местом, чтобы открыть дверь
        private const int Place = 5, SidePlace = 6, StreetPlace = 11;

        // Карман вглубь и сколько за ним остаётся свободной земли
        private const int Depth = 11, SideDepth = 13, Behind = 3;

        // Мест в ряду, дальше островок с деревом
        private const int MinPlaces = 3, MaxPlaces = 9, Island = 12;

        // До угла проезда и до другой дороги
        private const int ToTurn = 10;
        private const float MinTaken = 0.75f, MaxTaken = 0.95f;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        // Сюда карман не заходит
        private readonly bool[,] _busy;

        // Ряды мест: нижний левый угол машины и как она стоит
        private readonly List<Row> _rows = new();

        private readonly List<TrailLine> _walks = new();

        private class Row {
            public readonly List<Vector2Int> Cars = new();
            public bool IsAcross, IsNoseUp, IsFront, IsStreet, IsMirrored;
        }

        public ParkingPlanner(DistrictPlan plan, int seed) {
            _random = new Random(seed);
            _plan = plan;
            _busy = new bool[plan.Area.width, plan.Area.height];
        }

        public void PlanDrives() {
            MarkBusy();
            foreach (RoadLine drive in _plan.Roads.Where(r => r.IsDrive && !r.IsPocket && r.Width == CourtyardPlanner.DriveWidth).ToList()) {
                for (int i = 1; i < drive.Points.Count; i++) {
                    Vector2 from = Vector2.Min(drive.Points[i - 1], drive.Points[i]), to = Vector2.Max(drive.Points[i - 1], drive.Points[i]);
                    bool isAcross = to.y - from.y < 1f;
                    if (!isAcross && to.x - from.x > 1f) {
                        continue;
                    }

                    foreach (int side in new[] { -1, 1 }) {
                        AddRows(drive, from, to, isAcross, side);
                    }
                }
            }

            foreach (TrailLine walk in _walks) {
                _plan.Paths.UnionWith(walk.GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
            }
        }

        // После остановок и знаков: они тоже стоят на газоне между бордюром и тротуаром
        public void PlanStreets() {
            MarkBusy();
            const float minLawn = 4f, step = 1f;
            foreach (RoadLine street in _plan.Roads.Where(r => r.HasSidewalks && GetVerge(r) >= minLawn).ToList()) {
                float length = CityCurve.GetLength(street.Points);
                foreach (int side in new[] { -1, 1 }) {
                    float start = -1f;
                    for (float along = 0f; along <= length + step; along += step) {
                        bool isFree = along <= length && IsBayFree(street, along, side);
                        if (isFree && start < 0f) {
                            start = along;
                        } else if (!isFree && start >= 0f) {
                            AddBays(street, start, along - step, side);
                            start = -1f;
                        }
                    }
                }
            }
        }

        private void MarkBusy() {
            const int toFacade = 7, toWall = 4, toLot = 3, toGround = 3;
            System.Array.Clear(_busy, 0, _busy.Length);
            foreach (PlacedHouse house in _plan.Houses) {
                int front = house.Plan.IsPublic || house.Plan.IsApartments ? toFacade : toWall + 2;
                Mark(new RectInt(house.Drawn.xMin - toWall, house.Drawn.yMin - front, house.Drawn.width + 2 * toWall, house.Drawn.height + front + 1));
                Mark(house.Plot);
                Mark(house.Grounds);
            }

            _plan.Lots.ForEach(l => Mark(Widen(l, toLot)));
            _plan.Playgrounds.Concat(_plan.Surfaces).Concat(_plan.Gardens).ToList().ForEach(g => Mark(Widen(g, toGround)));
            foreach (Vector2Int cell in _plan.Paths.Concat(_plan.Objects.SelectMany(o => o.Footprint.GetCells()))) {
                Mark(new RectInt(cell, Vector2Int.one));
            }

            _plan.Pavilions.ForEach(p => Mark(Widen(p.Drawn, toGround)));
        }

        private static RectInt Widen(RectInt area, int by) => new(area.xMin - by, area.yMin - by, area.width + 2 * by, area.height + 2 * by);

        private void Mark(RectInt area) {
            for (int x = Mathf.Max(0, area.xMin); x < Mathf.Min(_plan.Area.width, area.xMax); x++) {
                for (int y = Mathf.Max(0, area.yMin); y < Mathf.Min(_plan.Area.height, area.yMax); y++) {
                    _busy[x, y] = true;
                }
            }
        }

        // Куда ещё помещается столбец клеток от края проезда до конца кармана
        private void AddRows(RoadLine drive, Vector2 from, Vector2 to, bool isAcross, int side) {
            int start = Mathf.CeilToInt(isAcross ? from.x : from.y), end = Mathf.FloorToInt(isAcross ? to.x : to.y), depth = isAcross ? Depth : SideDepth, pitch = isAcross ? Place : SidePlace;
            float middle = isAcross ? from.y : from.x, half = drive.Width / 2f;
            int near = Mathf.CeilToInt(half + RoadLine.ShoulderWidth + 1f), far = Mathf.CeilToInt(half + depth + Behind);
            int free = 0;
            for (int at = start; at <= end + 1; at++) {
                if (at <= end && IsColumnFree(at)) {
                    free++;
                    continue;
                }

                if (free > 0) {
                    FillRun(at - free, at);
                }

                free = 0;
            }

            bool IsColumnFree(int at) {
                // Проезд с карманом и тротуаром за ним целиком в этой клетке: соседняя о машинах не знает и провела бы между ними бордюр
                const int walk = 3;
                if (!_plan.Area.Contains(GetCell(at, 0)) || !_plan.Area.Contains(GetCell(at, far + walk))) {
                    return false;
                }

                for (int away = near; away <= far; away++) {
                    Vector2Int cell = GetCell(at, away);
                    if (!_plan.Area.Contains(cell) || _busy[cell.x, cell.y] || _plan.RoadCells.Contains(cell)) {
                        return false;
                    }
                }

                return true;
            }

            Vector2Int GetCell(int at, int away) => Vector2Int.RoundToInt(isAcross ? new Vector2(at, middle + side * away) : new Vector2(middle + side * away, at));

            // У поворота и у другой дороги до кармана остаётся газон, у стены хватает пары клеток
            void FillRun(int left, int right) {
                const int atWall = 7;
                left += IsAtRoad(left - 1) ? ToTurn : atWall;
                right -= IsAtRoad(right) ? ToTurn : atWall;
                bool isNext = false;
                while (right - left >= MinPlaces * pitch) {
                    int count = Mathf.Min((right - left) / pitch, MaxPlaces), length = count * pitch;
                    // Последний ряд не остаётся огрызком
                    int rest = right - left - length - Island;
                    if (rest > 0 && rest < MinPlaces * pitch && count > MinPlaces + 1) {
                        count -= 2;
                        length = count * pitch;
                    }

                    AddRow(left, count, isNext);
                    isNext = true;
                    left += length + Island;
                }
            }

            bool IsAtRoad(int at) => at <= start || at >= end || Enumerable.Range(near, far - near + 1).Select(a => GetCell(at, a)).Any(c => !_plan.Area.Contains(c) || _plan.RoadCells.Contains(c));

            void AddRow(int left, int count, bool isNext) {
                int length = count * pitch;
                float shift = half + depth / 2f - 0.5f, center = middle + side * shift;
                RoadLine pocket = new() { Width = depth, IsPocket = true, IsDrive = true, Name = drive.Name, Points = isAcross ? new List<Vector2> { new(left, center), new(left + length, center) } : new List<Vector2> { new(center, left), new(center, left + length) } };
                _plan.Roads.Add(pocket);
                Row row = new() { IsAcross = !isAcross, IsNoseUp = side > 0, IsMirrored = side > 0 };
                for (int i = 0; i < count; i++) {
                    int at = left + i * pitch;
                    row.Cars.Add(isAcross ? new Vector2Int(at + 1, Mathf.RoundToInt(center) - 4) : new Vector2Int(Mathf.RoundToInt(center) - 4, at + 2));
                    if (i > 0) {
                        _plan.Markings.Add(isAcross ? new Rect(at, center - depth / 2f + 0.5f, CourtyardPlanner.LineWidth, depth - 1f) : new Rect(center - depth / 2f + 0.5f, at + 0.4f, depth - 1f, CourtyardPlanner.LineWidth));
                    }
                }

                AddWalk();
                _rows.Add(row);
                RectInt taken = new() { min = Vector2Int.FloorToInt(Vector2.Min(pocket.Points[0], pocket.Points[1]) - Vector2.one * (isAcross ? new Vector2(1f, depth / 2f) : new Vector2(depth / 2f, 1f))), max = Vector2Int.CeilToInt(Vector2.Max(pocket.Points[0], pocket.Points[1]) + (isAcross ? new Vector2(1f, depth / 2f) : new Vector2(depth / 2f, 1f))) };
                _plan.RoadCells.UnionWith(taken.GetCells().Where(_plan.Area.Contains));

                // Тротуар обходит машины сзади. Дальше вдоль проезда его продолжит FootwayPlanner
                void AddWalk() {
                    const float aside = 4.6f, behind = 0.9f;
                    float back = half + depth + behind, kerb = FootwayPlanner.ToDrive;
                    List<Vector2> way = new[] { (left - aside, kerb), (left - aside, back), (left + length + aside, back), (left + length + aside, kerb) }
                        .Select(p => isAcross ? new Vector2(p.Item1, middle + side * p.Item2) : new Vector2(middle + side * p.Item2, p.Item1)).ToList();
                    _plan.AddTrail(way, CommonGroundPlanner.FootwayHalfWidth, true);
                    _plan.Trails[^1].IsAtKerb = true;
                    _walks.Add(_plan.Trails[^1]);
                    if (isNext) {
                        // За островком между рядами тротуар не прерывается
                        _plan.AddTrail(new[] { left - Island, left }.Select(a => isAcross ? new Vector2(a, middle + side * back) : new Vector2(middle + side * back, a)).ToList(), CommonGroundPlanner.FootwayHalfWidth, true);
                        _plan.Trails[^1].IsAtKerb = true;
                        _walks.Add(_plan.Trails[^1]);
                    }
                }
            }
        }

        // Полоса между бордюром и тротуаром здесь пуста, а улица идёт почти ровно: наискось машины не нарисованы
        private bool IsBayFree(RoadLine street, float along, int side) {
            const float maxSlope = 0.03f, toCrossing = 7f, toZebra = 9f;
            (Vector2 point, Vector2 direction) = CityCurve.GetPoint(street.Points, along);
            if (Mathf.Min(Mathf.Abs(direction.x), Mathf.Abs(direction.y)) > maxSlope || _plan.Zebras.TryGetValue(street, out List<float> zebras) && zebras.Any(z => Mathf.Abs(z - along) < toZebra)) {
                return false;
            }

            Vector2 aside = Vector2.Perpendicular(direction) * side, middle = point + aside * (street.Width / 2f + GetVerge(street) / 2f);
            // Карман не пересекает границу клетки карты: вторую его половину никто бы не нарисовал
            const float under = 3f;
            for (float away = street.Width / 2f - under; away <= street.Width / 2f + GetVerge(street) + under; away++) {
                Vector2Int cell = Vector2Int.RoundToInt(point + aside * away);
                bool isVerge = away > street.Width / 2f && away <= street.Width / 2f + GetVerge(street);
                if (!_plan.Area.Contains(cell) || isVerge && _busy[cell.x, cell.y]) {
                    return false;
                }
            }

            return !_plan.Roads.Any(r => r != street && (!r.IsPocket || IsLotEntry(r)) && CityCurve.IsNear(r.Points, middle, r.Width / 2f + toCrossing)) && IsNearHouses(middle);
        }

        // Въезд на стоянку той же ширины, что и проезд, а карманы уже или шире его
        private static bool IsLotEntry(RoadLine road) => road.IsPocket && Mathf.Approximately(road.Width, CourtyardPlanner.DriveWidth);

        // Сколько земли у бордюра можно занять машинами. В центре карман врезан в широкий тротуар
        private static float GetVerge(RoadLine street) => street.IsCentral ? CarBay : street.Lawn;

        // За городом у обочины не паркуются
        private bool IsNearHouses(Vector2 point) {
            const int reach = 50;
            return _plan.Houses.Any(h => !h.Plan.IsPrivate && Widen(h.Area, reach).Contains(Vector2Int.RoundToInt(point)));
        }

        private void AddBays(RoadLine street, float from, float to, int side) {
            const int most = 6, gap = 12;
            const float inset = 2f;
            (from, to) = (from + inset, to - inset);
            while (to - from >= 2 * StreetPlace) {
                int count = Mathf.Min(Mathf.FloorToInt((to - from) / StreetPlace), _random.Range(2, most));
                float length = count * StreetPlace;
                List<Vector2> middle = new();
                Row row = new() { IsStreet = true };
                foreach (float along in new[] { from, from + length }) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(street.Points, along);
                    middle.Add(point + Vector2.Perpendicular(direction) * (side * (street.Width / 2f + CarBay / 2f - 0.5f)));
                }

                bool isAcross = Mathf.Abs(middle[1].x - middle[0].x) > Mathf.Abs(middle[1].y - middle[0].y);
                row.IsAcross = isAcross;
                // Движение правостороннее: у верхнего бордюра машина стоит капотом влево, у левого — носом к нам
                Vector2 inner = CityCurve.GetPoint(street.Points, from).point;
                row.IsMirrored = middle[0].y > inner.y;
                row.IsFront = middle[0].x < inner.x;
                for (int i = 0; i < count; i++) {
                    Vector2 center = Vector2.Lerp(middle[0], middle[1], (i + 0.5f) / count);
                    row.Cars.Add(Vector2Int.RoundToInt(center - (isAcross ? new Vector2(4.5f, 1.5f) : new Vector2(2f, 4.5f))));
                }

                _plan.Roads.Add(new RoadLine { Points = middle, Width = CarBay, IsPocket = true, IsDrive = true, Name = street.Name });
                _rows.Add(row);
                from += length + gap;
            }
        }

        private const float CarBay = 5f;

        // Днём и ночью стоят одни и те же машины: они преграждают путь, и карта не должна меняться. Почти всё занято
        public void AddCars() {
            foreach (Row row in _rows) {
                float chance = Mathf.Lerp(MinTaken, MaxTaken, (float)_random.NextDouble());
                FurniturePlan previous = null;
                foreach (Vector2Int place in row.Cars.Where(_ => _random.Chance(chance))) {
                    FurniturePlan car = row.IsAcross ? CityCars.CreateAcross(_random, place, previous) : row.IsStreet ? CityCars.CreateAlong(_random, place, row.IsFront, previous) : CityCars.CreateParked(_random, place, row.IsNoseUp, previous);
                    car.IsMirrored = row.IsAcross && (row.IsStreet ? row.IsMirrored : _random.Chance(0.3f) != row.IsMirrored);
                    if (!car.Footprint.GetCells().All(_plan.IsWalkable) || _plan.IsTouchingPavilion(car.Drawn)) {
                        continue;
                    }

                    _plan.AddObject(car);
                    previous = car;
                }
            }
        }
    }
}
