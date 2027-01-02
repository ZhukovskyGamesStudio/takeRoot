using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Земля за многоэтажкой. Пока дом цел, её закрывают верхние этажи, но у дома базы крыша снята, и двор за ним виден всегда.
    // Всё здесь ниже крыши: над целым домом ничего не торчит
    public class BackyardPlanner {
        private const int ToWay = 8, MaxWay = 40;
        private const float WayWidth = 1.5f;

        // Шаг рядов вглубь и мест в ряду
        private const int RowStep = 14, PlaceStep = 9;

        private readonly DistrictPlan _plan;
        private readonly int _seed;

        public BackyardPlanner(DistrictPlan plan, int seed) {
            _plan = plan;
            _seed = seed;
        }

        public void PlanAll() {
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments || h.Plan.IsPublic)) {
                // Своя случайность от места: остальной район от двора не зависит
                Plan(house, new Random(_seed * 397 ^ house.Position.x * 1009 ^ house.Position.y));
            }
        }

        private void Plan(PlacedHouse house, Random random) {
            const int smallest = 12, edge = 2;
            RectInt yard = new() { min = new Vector2Int(house.Area.xMin, house.Area.yMax), max = house.Drawn.max };
            if (yard.height < smallest) {
                return;
            }

            AddWay(yard);
            bool isOld = house.Plan.IsLowRise;
            // Лавки и сушилки у самой дорожки, дальше деревья ровными рядами
            int beside = yard.yMin + ToWay + 3, step = random.Range(PlaceStep, PlaceStep + 3);
            bool isBench = true;
            for (int x = yard.xMin + edge + random.Range(2, PlaceStep); x < yard.xMax - edge; x += 2 * PlaceStep + random.Range(0, PlaceStep), isBench = !isBench) {
                if (isBench) {
                    AddBench(new Vector2Int(x, beside), yard);
                } else if (isOld || random.Chance(0.2f)) {
                    TryPut(new FurniturePlan { Type = isOld ? FurnitureType.Clothesline : FurnitureType.CarpetRack, Position = new Vector2Int(x, beside + 1) }, yard);
                }
            }

            for (int y = beside + 5; y < yard.yMax - edge; y += RowStep) {
                for (int x = yard.xMin + edge + 2; x < yard.xMax - edge; x += step) {
                    AddTree(new Vector2Int(x, y), yard, random);
                }
            }
        }

        // Вдоль задней стены от торца до торца и дальше до ближайшего тротуара или проезда. Люк или столб на пути обходится другим рядом
        private void AddWay(RectInt yard) {
            // За краем крыши дорожка вдоль стены ничего бы не огибала
            const int tries = 4, underRoof = 3;
            for (int y = yard.yMin + ToWay; y < Mathf.Min(yard.yMin + ToWay + tries, yard.yMax - underRoof); y++) {
                if (Enumerable.Range(yard.xMin, yard.width).All(x => _plan.IsFree(new RectInt(x, y - 1, 1, 3))) && TryAddWay(yard, y)) {
                    return;
                }
            }
        }

        private bool TryAddWay(RectInt yard, int y) {
            // Глухой конец не торчит из-за угла целого дома
            const int inside = 3;
            Vector2Int? west = FindEnd(new Vector2Int(yard.xMin, y), Vector2Int.left), east = FindEnd(new Vector2Int(yard.xMax - 1, y), Vector2Int.right);
            west ??= AddCorner(yard, y, true);
            east ??= AddCorner(yard, y, false);
            Vector2Int left = west ?? new Vector2Int(yard.xMin + inside, y), right = east ?? new Vector2Int(yard.xMax - 1 - inside, y);
            if (west == null && east == null) {
                // По сторонам тесно: выход через двор назад, к проезду за домом
                const int fromCorner = 4, step = 3;
                int middle = (yard.xMin + yard.xMax) / 2;
                (left, right) = (left + Vector2Int.right * fromCorner, right + Vector2Int.left * fromCorner);
                foreach (int x in Enumerable.Range(0, yard.width / step).Select(i => left.x + i * step).Where(x => x <= right.x).OrderBy(x => Mathf.Abs(x - middle))) {
                    if (FindEnd(new Vector2Int(x, y), Vector2Int.up, yard.height + MaxWay) is { } back) {
                        AddPaved(new Vector2(x, y), back);
                        AddPaved(left, right);
                        return true;
                    }
                }

                return false;
            }

            AddPaved(left, right);
            return true;
        }

        // Сбоку сосед вплотную: вдоль торца вперёд, к дорожке у подъездов
        private Vector2Int? AddCorner(RectInt yard, int y, bool isWest) {
            const int aside = 6, depth = 60, shortest = 10;
            Vector2Int corner = new(isWest ? yard.xMin - aside : yard.xMax - 1 + aside, y);
            int from = Mathf.Min(corner.x, yard.xMin), to = Mathf.Max(corner.x, yard.xMax);
            if (!_plan.Area.Contains(corner) || Enumerable.Range(from, to - from).Where(x => x < yard.xMin || x >= yard.xMax).Any(x => !_plan.IsFree(new RectInt(x, y - 1, 1, 3))) || FindEnd(corner, Vector2Int.down, depth) is not { } end || corner.y - end.y < shortest) {
                return null;
            }

            AddPaved(corner, end);
            return corner;
        }

        private void AddPaved(Vector2 from, Vector2 to) {
            _plan.AddTrail(new List<Vector2> { from, to }, WayWidth, true);
            _plan.Paths.UnionWith(_plan.Trails[^1].GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
        }

        private Vector2Int? FindEnd(Vector2Int from, Vector2Int way, int longest = MaxWay) {
            const float kerb = 1.2f;
            Vector2Int beside = new(way.y, way.x);
            for (int i = 1; i < longest; i++) {
                Vector2Int cell = from + way * i;
                if (!_plan.Area.Contains(cell)) {
                    return null;
                }

                if (_plan.RoadCells.Contains(cell) || _plan.Trails.Any(t => t.IsPaved && CityCurve.IsNear(t.Points, cell, t.HalfWidth + kerb))) {
                    bool isAtCars = _plan.Lots.Any(l => l.Contains(cell)) || _plan.Roads.Any(r => r.IsPocket && CityCurve.IsNear(r.Points, cell, r.Width / 2f + RoadLine.ShoulderWidth));
                    return isAtCars ? null : _plan.GetJoint(cell, way, WayWidth) is { } joint ? Vector2Int.RoundToInt(joint - (Vector2)way * 0.3f) : cell + 2 * way;
                }

                if (new[] { cell, cell + beside, cell - beside }.Any(c => !_plan.IsFree(c)) || _plan.Houses.Any(h => h.Drawn.Contains(cell) && !h.Drawn.Contains(from) || h.Plot.Contains(cell) || h.Grounds.Contains(cell)) || _plan.Playgrounds.Any(g => g.Contains(cell))) {
                    return null;
                }
            }

            return null;
        }

        private void AddBench(Vector2Int cell, RectInt yard) {
            FurniturePlan bench = new() { Type = FurnitureType.Bench, Position = cell };
            if (TryPut(bench, yard)) {
                TryPut(new FurniturePlan { Type = FurnitureType.StreetBin, Position = new Vector2Int(bench.Footprint.xMax + 1, cell.y) }, yard);
            }
        }

        // Рисунок целиком над двором: выше крыши не поднимается и за углы дома не выходит
        private bool TryPut(FurniturePlan item, RectInt yard) {
            if (!IsInside(item.Drawn, yard) || !_plan.IsFree(item.Footprint) || _plan.IsNearTrail(item.Footprint, 0) || _plan.Objects.Any(o => o.Drawn.Overlaps(item.Drawn) && yard.Overlaps(o.Drawn))) {
                return false;
            }

            _plan.AddObject(item);
            return true;
        }

        private void AddTree(Vector2Int cell, RectInt yard, Random random) {
            // Сирень ниже всех и влезает за любым домом
            List<(FurnitureType type, int view)> kinds = new() { (FurnitureType.RegularTree, TreePlanner.FirstSmall), (FurnitureType.RegularTree, TreePlanner.FirstShrub + random.Range(0, TreePlanner.ShrubViews - 1)), (FurnitureType.Birch, random.Range(0, 2)), (FurnitureType.RegularTree, TreePlanner.FirstSmall + 1) };
            foreach ((FurnitureType type, int view) in kinds.OrderBy(_ => random.Next())) {
                RectInt crown = TreePlanner.GetCrown(type, view, cell);
                if (!IsInside(crown, yard) || !_plan.IsFree(new RectInt(cell.x - 1, cell.y - 1, 3, 3)) || _plan.Trails.Any(t => t.IsPaved && CityCurve.IsNear(t.Points, cell, t.HalfWidth + 1.5f)) || _plan.Objects.Any(o => o.Drawn.Overlaps(crown) && o.Type is FurnitureType.Bench or FurnitureType.Clothesline or FurnitureType.CarpetRack)) {
                    continue;
                }

                _plan.AddObject(new FurniturePlan { Type = type, View = view, Position = cell, IsMirrored = random.Chance(0.5f) });
                return;
            }
        }

        private static bool IsInside(RectInt drawn, RectInt yard) => drawn.xMin >= yard.xMin && drawn.xMax <= yard.xMax && drawn.yMax < yard.yMax;
    }
}
