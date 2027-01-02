using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Пустой травы в городе не бывает: большой газон делит мощёная дорожка от проезда к проезду, а где места много, там площадка с лавками
    public class LawnPlanner {
        // Меньше одиннадцати метров газон уже никому не нужен
        private const int SmallestLawn = 22, MaxWay = 50, Under = 2, MaxTries = 24;

        // Площадка отдыха и сколько травы вокруг неё
        private static readonly Vector2Int Square = new(20, 11);
        private const int SquareLawn = 32, MaxSquares = 2;
        private const float SquaresApart = 110f, ToHouse = 90f;
        private const float WayWidth = 1.5f, WaysApart = 44f;

        private readonly DistrictPlan _plan;
        private readonly System.Func<Vector2Int, bool> _isWild;
        private readonly bool[,] _lawn;
        private readonly List<Vector2> _squares = new();
        private readonly List<List<Vector2>> _ways = new();

        public LawnPlanner(DistrictPlan plan, System.Func<Vector2Int, bool> isWild) {
            _plan = plan;
            _isWild = isWild;
            _lawn = new bool[plan.Area.width, plan.Area.height];
        }

        public void PlanAll() {
            FindLawn();
            AddServiceWays();
            for (int i = 0; i < MaxTries; i++) {
                RectInt lawn = FindLargest();
                if (lawn.width < SmallestLawn) {
                    return;
                }

                if (!TryAddSquare(lawn) && !TryAddWay(lawn)) {
                    // Сюда ни с одной стороны не подойти, или рядом уже есть дорожка
                    Close(lawn);
                }
            }
        }

        private void FindLawn() {
            const int toWall = 4, toGround = 3;
            foreach (Vector2Int cell in _plan.Area.GetCells()) {
                _lawn[cell.x, cell.y] = _plan.IsFree(cell) && !_isWild(cell);
            }

            foreach (PlacedHouse house in _plan.Houses) {
                Close(Widen(house.Drawn, toWall));
                Close(house.Plot);
                Close(house.Grounds);
            }

            _plan.Gardens.Concat(_plan.Lots).ToList().ForEach(Close);
            _plan.Playgrounds.ForEach(g => Close(Widen(g, toGround)));
            foreach (TrailLine trail in _plan.Trails.Where(t => t.IsPaved)) {
                Close(trail);
            }
        }

        private static RectInt Widen(RectInt area, int by) => new(area.xMin - by, area.yMin - by, area.width + 2 * by, area.height + 2 * by);

        private void Close(RectInt area) {
            foreach (Vector2Int cell in area.GetCells().Where(_plan.Area.Contains)) {
                _lawn[cell.x, cell.y] = false;
            }
        }

        private void Close(TrailLine trail) {
            foreach (Vector2Int cell in trail.GetCells().Where(_plan.Area.Contains)) {
                _lawn[cell.x, cell.y] = false;
            }
        }

        // Самый большой пустой квадрат
        private RectInt FindLargest() {
            int width = _plan.Area.width, height = _plan.Area.height;
            int[,] sizes = new int[width + 1, height + 1];
            RectInt best = default;
            for (int x = 1; x <= width; x++) {
                for (int y = 1; y <= height; y++) {
                    int size = _lawn[x - 1, y - 1] ? 1 + Mathf.Min(sizes[x - 1, y], sizes[x, y - 1], sizes[x - 1, y - 1]) : 0;
                    sizes[x, y] = size;
                    if (size > best.width) {
                        best = new RectInt(x - size, y - size, size, size);
                    }
                }
            }

            return best;
        }

        // Лавки нарисованы лицом к нам, поэтому стоят у верхнего края, снизу цветник
        private bool TryAddSquare(RectInt lawn) {
            const int binGap = 1, edge = 2;
            Vector2Int center = Vector2Int.RoundToInt(lawn.center);
            if (lawn.width < SquareLawn || _squares.Count >= MaxSquares || _squares.Any(s => Vector2.Distance(s, center) < SquaresApart) || !_plan.Houses.Any(h => h.Plan.IsApartments && Vector2.Distance(h.Area.center, center) < ToHouse)) {
                return false;
            }

            RectInt place = new(center - Square / 2, Square);
            List<List<Vector2>> ways = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }.Select(w => FindWay(center, w)).Where(w => w != null).OrderBy(CityCurve.GetLength).Take(3).ToList();
            if (ways.Count == 0 || !place.GetCells().All(_plan.IsFree)) {
                return false;
            }

            _squares.Add(center);
            _plan.Pave(new Vector2(place.xMin + 0.5f, place.center.y), new Vector2(place.xMax - 1.5f, place.center.y), Vector2.up, place.height / 2f);
            ways.ForEach(AddWay);
            int bench = FurnitureShapes.Get(FurnitureType.Bench).Width, strip = FurnitureShapes.Get(FurnitureType.FlowerStrip).Width, top = place.yMax - edge;
            foreach (int x in new[] { place.xMin + edge, place.xMax - edge - bench - 1 }) {
                Put(FurnitureType.Bench, x, top);
                Put(FurnitureType.StreetBin, x < center.x ? x + bench + binGap : x - binGap - 1, top);
            }

            foreach (int x in new[] { place.xMin + edge, place.xMax - edge - strip }) {
                Put(FurnitureType.FlowerStrip, x, place.yMin + edge);
            }

            Close(Widen(place, edge));
            return true;

            // Дорожка, которая входит сверху или снизу, остаётся свободной
            void Put(FurnitureType type, int x, int y) {
                FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
                if (item.Footprint.GetCells().All(_plan.IsWalkable) && !ways.Any(w => item.Footprint.GetCells().Any(c => CityCurve.IsNear(w, c, WayWidth)))) {
                    _plan.AddObject(item);
                }
            }
        }

        // Насквозь, по той стороне, где короче
        private bool TryAddWay(RectInt lawn) {
            Vector2Int center = Vector2Int.RoundToInt(lawn.center);
            List<Vector2> best = null;
            foreach ((Vector2Int first, Vector2Int second) in new[] { (Vector2Int.up, Vector2Int.down), (Vector2Int.left, Vector2Int.right) }) {
                if (FindWay(center, first) is { } there && FindWay(center, second) is { } back) {
                    List<Vector2> way = new() { there[1], back[1] };
                    if (best == null || CityCurve.GetLength(way) < CityCurve.GetLength(best)) {
                        best = way;
                    }
                }
            }

            // Насквозь не пройти, мешают гаражи или дом: через угол, от одного тротуара к другому
            best ??= FindCorner(center);

            // Частые дорожки рядом читаются грядками
            if (best == null || _ways.Any(w => Mathf.Abs(Vector2.Dot((w[1] - w[0]).normalized, (best[1] - best[0]).normalized)) > 0.5f && CityCurve.IsNear(w, Vector2.Lerp(best[0], best[1], 0.5f), WaysApart))) {
                return false;
            }

            _ways.Add(best);
            AddWay(best);
            AddBenches(best);
            return true;
        }

        private List<Vector2> FindCorner(Vector2Int center) {
            return (from vertical in new[] { Vector2Int.up, Vector2Int.down }
                from aside in new[] { Vector2Int.left, Vector2Int.right }
                let there = FindWay(center, vertical)
                let back = FindWay(center, aside)
                where there != null && back != null
                select new List<Vector2> { there[1], center, back[1] }).OrderBy(CityCurve.GetLength).FirstOrDefault();
        }

        // Лавки лицом к нам, над дорожкой, которая идёт поперёк
        private void AddBenches(List<Vector2> way) {
            const float shortest = 16f;
            const int binGap = 1, above = 3;
            for (int i = 1; i < way.Count; i++) {
                if (Mathf.Abs(way[i].y - way[i - 1].y) > 1f || Mathf.Abs(way[i].x - way[i - 1].x) < shortest) {
                    continue;
                }

                Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(way[i - 1], way[i], 0.5f)) + Vector2Int.up * above;
                FurniturePlan bench = new() { Type = FurnitureType.Bench, Position = cell }, bin = new() { Type = FurnitureType.StreetBin, Position = new Vector2Int(bench.Footprint.xMax + binGap, cell.y) };
                if (_plan.IsFree(bench.Footprint) && _plan.IsFree(bin.Footprint)) {
                    _plan.AddObject(bench);
                    _plan.AddObject(bin);
                }
            }
        }

        // К двери будки от служебного проезда, к магазину от машин за ним
        private void AddServiceWays() {
            const int longest = 12;
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.Scheme == HouseScheme.Transformer)) {
                Vector2Int door = new((house.Area.xMin + house.Area.xMax) / 2, house.Area.yMin - 1);
                if (FindWay(door, Vector2Int.down) is { } way && CityCurve.GetLength(way) < longest) {
                    AddWay(way);
                }
            }

            // Стоянка за магазином: вдоль торца от машин ко входу
            const int aside = 6, front = 3, under = 3, alongMarket = 90;
            foreach (PlacedHouse market in _plan.Houses.Where(h => h.Plan.IsSupermarket && !_plan.Lots.Any(l => l.yMax <= h.Area.yMin && l.xMin < h.Area.xMax && l.xMax > h.Area.xMin))) {
                int y = market.Area.yMin - front;
                List<Vector2> around = new[] { (corner: market.Area.xMin - aside, wall: market.Area.xMin + under), (corner: market.Area.xMax - 1 + aside, wall: market.Area.xMax - 1 - under) }
                    .Where(s => _plan.Area.Contains(new Vector2Int(s.corner, y)) && _plan.IsWalkable(new Vector2Int(s.corner, y)))
                    .Select(s => (s, way: FindWay(new Vector2Int(s.corner, y), Vector2Int.up, alongMarket))).Where(w => w.way != null)
                    .Select(w => new List<Vector2> { new(w.s.wall, y), w.way[0], w.way[1] }).OrderBy(CityCurve.GetLength).FirstOrDefault();
                if (around != null) {
                    AddWay(around);
                }
            }
        }

        // До тротуара, проезда или другой дорожки
        private List<Vector2> FindWay(Vector2Int from, Vector2Int way, int longest = MaxWay) {
            Vector2Int side = new(way.y, way.x);
            for (int i = 1; i < longest; i++) {
                Vector2Int cell = from + way * i;
                // Соседняя клетка карты об этой дорожке не знает
                if (!_plan.Area.Contains(cell)) {
                    return null;
                }

                if (_plan.RoadCells.Contains(cell) || _plan.Trails.Any(t => t.IsPaved && CityCurve.IsNear(t.Points, cell, t.HalfWidth))) {
                    return IsAtCars(cell) ? null : new List<Vector2> { from, _plan.GetJoint(cell, way, WayWidth) ?? cell + way * Under };
                }

                // По отмостке вдоль стены дорожку не кладут
                if (i > ApronPlan.Depth && new[] { cell + 2 * side, cell - 2 * side }.Any(_plan.ApronCells.Contains)) {
                    return null;
                }

                if (new[] { cell, cell + side, cell - side }.Any(c => !_plan.IsWalkable(c)) || _plan.Houses.Any(h => h.Drawn.Contains(cell) || h.Plot.Contains(cell) || h.Grounds.Contains(cell)) || _plan.Gardens.Any(g => g.Contains(cell)) || _plan.Playgrounds.Any(g => g.Contains(cell))) {
                    return null;
                }
            }

            return null;
        }

        // В стоящие машины дорожка не упирается
        private bool IsAtCars(Vector2Int cell) => _plan.Lots.Any(l => Widen(l, 1).Contains(cell)) || _plan.Roads.Any(r => r.IsPocket && CityCurve.IsNear(r.Points, cell, r.Width / 2f + RoadLine.ShoulderWidth)) && !_plan.Trails.Any(t => t.IsPaved && CityCurve.IsNear(t.Points, cell, t.HalfWidth));

        private void AddWay(List<Vector2> way) {
            _plan.AddTrail(way, WayWidth, true);
            _plan.Paths.UnionWith(_plan.Trails[^1].GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
            Close(_plan.Trails[^1]);
        }
    }
}
