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

        public CommonGroundPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
            _houses = plan.Houses.Where(h => h.Plan.IsApartments).ToList();
        }

        public void PlanAll() {
            WearVerges();
            WearNearSheds();
            foreach (PlacedHouse house in _houses) {
                AddShortcuts(house);
            }

            foreach (PlacedHouse house in _houses) {
                AddPalisade(house);
                AddGardens(house);
                AddLooseCars(house);
                WearYard(house);
            }

            ParkAlongStreets();
        }

        // На обочины съезжают и ставят колёса: трава у проездов и улиц без тротуара вытоптана
        private void WearVerges() {
            const float verge = 4.5f;
            foreach (RoadLine road in _plan.Roads.Where(r => !r.HasSidewalks && _houses.Any(h => CityCurve.GetNearest(r.Points, h.Area.center).distance < 80f))) {
                for (int i = 1; i < road.Points.Count; i++) {
                    _plan.AddWorn(road.Points[i - 1], road.Points[i], road.Width / 2f + verge);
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

        // Между домами, магазинами, сараями и остановками ходят по прямой, а не по проездам
        private void AddShortcuts(PlacedHouse house) {
            const int maxCount = 3, minLength = 16, maxLength = 110;
            Vector2 start = _random.Pick(GetDoorsteps(house).ToList());
            IEnumerable<Vector2> targets = _plan.Houses.Where(h => h != house && !h.Plan.IsPrivate && h.Plan.Scheme != HouseScheme.Transformer).SelectMany(h => GetDoorsteps(h).Take(1))
                .Concat(_plan.Pavilions.Select(p => new Vector2(p.Footprint.center.x, p.Footprint.yMin - 2)))
                .Concat(_plan.Playgrounds.Select(p => p.center + Vector2.down * p.height / 2f));
            int count = 0;
            foreach (Vector2 target in targets.OrderBy(t => (t - start).sqrMagnitude)) {
                float length = Vector2.Distance(start, target);
                if (length > maxLength || count == maxCount) {
                    return;
                }

                if (length > minLength && TryAddShortcut(start, target)) {
                    count++;
                }
            }
        }

        private static IEnumerable<Vector2> GetDoorsteps(PlacedHouse house) {
            const int distance = 5;
            return house.Plan.Passages.Where(p => p.IsEntrance).Select(p => new Vector2(house.Position.x + p.Area.xMin + p.Area.width / 2, house.Position.y + p.Area.yMin - distance));
        }

        // Почти прямая, слегка в обход, если мешает угол или куст
        private bool TryAddShortcut(Vector2 from, Vector2 to) {
            const float step = 0.5f;
            const int bends = 8;
            const float doorstep = 7f;
            Vector2 aside = Vector2.Perpendicular(to - from).normalized;
            List<RectInt> drawn = _houses.Select(h => new RectInt(h.Drawn.xMin - 1, h.Drawn.yMin, h.Drawn.width + 2, h.Drawn.height + 1)).ToList();
            foreach (float bend in new[] { 0.06f, -0.06f, 0.18f, -0.18f, 0.32f, -0.32f }) {
                Vector2 middle = (from + to) / 2f + aside * (bend * Vector2.Distance(from, to));
                List<Vector2> points = Enumerable.Range(0, bends + 1).Select(i => i / (float)bends).Select(t => Vector2.Lerp(Vector2.Lerp(from, middle, t), Vector2.Lerp(middle, to, t), t)).ToList();
                HashSet<Vector2Int> cells = new();
                float length = CityCurve.GetLength(points);
                for (float along = 0f; along <= length; along += step) {
                    cells.UnionWith(new RectInt(Vector2Int.RoundToInt(CityCurve.GetPoint(points, along).point) - Vector2Int.one, Vector2Int.one * 3).GetCells());
                }

                if (!cells.All(c => _plan.IsWalkable(c) && !_plan.Houses.Any(h => h.Plan.IsPrivate && h.Plot.Contains(c)))) {
                    continue;
                }

                // Тропа, уходящая под нарисованную крышу, выглядит путём сквозь дом
                if (cells.Any(c => Vector2.Distance(c, from) > doorstep && Vector2.Distance(c, to) > doorstep && drawn.Any(r => r.Contains(c)))) {
                    continue;
                }

                _plan.Trails.Add(points);
                _plan.Paths.UnionWith(cells.Where(c => !_plan.RoadCells.Contains(c)));
                return true;
            }

            return false;
        }

        // Низкий забор перед кустами под окнами, у подъездов разрыв
        private void AddPalisade(PlacedHouse house) {
            const int distance = 4, doorGap = 7, minWidth = 6;
            const float chance = 0.7f;
            if (!house.Plan.IsLowRise || house.Plan.IsEndOn) {
                return;
            }

            RectInt area = house.Area;
            int y = area.yMin - distance, start = area.xMin;
            foreach (int door in house.Plan.Passages.Where(p => p.IsEntrance).Select(p => p.Area.xMin + house.Position.x).OrderBy(x => x).Append(area.xMax + doorGap)) {
                int end = Mathf.Min(area.xMax, door - doorGap + 1);
                if (end - start >= minWidth && _random.Chance(chance)) {
                    AddFenceRow(house, start, end, y);
                }

                start = door + doorGap + 1;
            }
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
            const int gateWidth = 2, bushStep = 2;
            _plan.Gardens.Add(area);
            int gate = _random.Range(area.xMin + 3, area.xMax - 5);
            AddFenceRow(house, area.xMin, gate, area.yMin);
            AddFenceRow(house, gate + gateWidth, area.xMax, area.yMin);
            AddFenceRow(house, area.xMin, area.xMax, area.yMax - 1);
            FurnitureShape bed = FurnitureShapes.Get(FurnitureType.VegetableBed);
            for (int y = area.yMin + 2; y + bed.Depth < area.yMax - 1; y += bed.Depth + 2) {
                for (int x = area.xMin + 3; x + bed.Width <= area.xMax - 3; x += bed.Width + 1) {
                    if (_random.Chance(0.95f)) {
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
                if (_plan.Houses.Any(h => h.Plan.IsPrivate && (h.Plot.Contains(Vector2Int.RoundToInt(from)) || h.Plot.Contains(Vector2Int.RoundToInt(to))))) {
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
