using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Деревья клетки города: вдоль улиц, у домов, рощами на пустырях и поодиночке на участках
    public class TreePlanner {
        // Столько рисунков берёзы в конфиге
        private const int BirchViews = 3;

        // Столько же и яблонь: их рисунки идут следом
        public const int BigTreeViews = 3;
        private const int NoView = -1;
        private const int CrownOverRoof = 3, TrunkHeight = 8;

        // Лавочки и дорожки у подъездов деревья не закрывают
        private const int EntrancesDepth = 9, UtilityFront = 5;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public TreePlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Середина каждой длинной тропы
        private HashSet<Vector2Int> _wideTrails = new();

        // Рядами вдоль улиц и домов, рощами только вдали от домов, посреди двора почти нет. Крона может заходить на край крыши, но не закрывает фасад и дорогу
        public void PlanAll() {
            const int attempts = 5000, yardDistance = 13, commonDistance = 24, groveDistance = 8, lived = 40, hedgeDistance = 16, lawnDistance = 30;
            const float grove = 0.6f;
            List<Vector2Int> trees = new();
            _wideTrails = _plan.Trails.Where(t => CityCurve.GetLength(t.Points) > 20f).SelectMany(t => Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(t.Points))).Select(i => Vector2Int.RoundToInt(CityCurve.GetPoint(t.Points, i).point))).ToHashSet();
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                AddTreeRow(trees, road.Points, road.Reach + 5f, 13f, 0.75f);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments)) {
                AddHouseTrees(trees, house);
            }

            // Вдоль проездов и просёлков деревья выросли сами
            foreach (RoadLine road in _plan.Roads.Where(r => !r.HasSidewalks && !r.IsYard && CityCurve.GetLength(r.Points) > 40f)) {
                AddTreeRow(trees, road.Points, road.Reach + 4f, 12f, 0.5f);
            }

            List<RectInt> yards = _plan.Houses.Where(h => !h.Plan.IsPrivate).Select(h => new RectInt(h.Area.min - Vector2Int.one * lived, h.Area.size + Vector2Int.one * (2 * lived))).ToList();
            float noise = _random.Range(0f, 1000f);
            List<RectInt> courts = _plan.Roads.Select(r => r.CourtGround).Where(c => c.width > 0).ToList();
            for (int i = 0; i < attempts; i++) {
                Vector2Int cell = new(_random.Range(_plan.Area.xMin + 5, _plan.Area.xMax - 7), _random.Range(_plan.Area.yMin + 2, _plan.Area.yMax - 15));
                bool isInYard = _plan.Houses.Any(h => h.Plot.Contains(cell));
                bool isGrove = Mathf.PerlinNoise(noise + cell.x / 45f, noise + cell.y / 45f) > grove, isCourt = courts.Any(c => c.Contains(cell)), isCommon = isCourt || yards.Any(y => y.Contains(cell));
                // У школы и детского сада деревья стоят вдоль ограды, на лужайке их мало
                RectInt grounds = _plan.Houses.Find(h => h.Grounds.Contains(cell))?.Grounds ?? default;
                bool isLawn = grounds.Contains(cell) && Mathf.Min(cell.x - grounds.xMin, grounds.xMax - cell.x, cell.y - grounds.yMin) > hedgeDistance;
                int distance = isLawn ? lawnDistance : isInYard ? yardDistance : isCommon ? commonDistance : groveDistance;
                if (isInYard || isCommon || isGrove) {
                    TryAddTree(trees, isInYard ? FurnitureType.RegularTree : ChooseTree(), cell, distance);
                }
            }
        }

        // Больше всего лип с ровной кроной, берёз меньше
        private FurnitureType ChooseTree() => _random.Chance(0.25f) ? FurnitureType.Birch : _random.Chance(0.65f) ? FurnitureType.RegularTree : FurnitureType.YoungTree;

        // Полосой за домом, у торцов и через проезд от подъездов. В каждой полосе чаще всего одна порода
        private void AddHouseTrees(List<Vector2Int> trees, PlacedHouse house) {
            const int step = 10, behind = 2, aside = 7, chanceToSkip = 3;
            RectInt area = house.Area, drawn = house.Drawn;
            int front = area.yMin - (house.Plan.IsEndOn ? 17 : 32);
            foreach ((Vector2Int from, Vector2Int to) in new[] { (new Vector2Int(area.xMin, drawn.yMax + behind), new Vector2Int(area.xMax, drawn.yMax + behind)), (new Vector2Int(area.xMin, front), new Vector2Int(area.xMax, front)),
                         (new Vector2Int(area.xMin - aside, area.yMin), new Vector2Int(area.xMin - aside, drawn.yMax)), (new Vector2Int(area.xMax + aside, area.yMin), new Vector2Int(area.xMax + aside, drawn.yMax)) }) {
                FurnitureType main = ChooseTree();
                float length = Vector2.Distance(from, to);
                for (float along = _random.Range(0f, step); along <= length; along += step + _random.Range(-3f, 5f)) {
                    Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(from, to, along / length)) + new Vector2Int(_random.Range(-1, 1), _random.Range(-2, 2));
                    if (_random.Range(0, chanceToSkip) > 0) {
                        FurnitureType type = _random.Chance(0.7f) ? main : ChooseTree();
                        // Широкой кроне между домами тесно, там растёт берёза или молодое деревце
                        if (!TryAddTree(trees, type, cell, step - 1) && !TryAddTree(trees, FurnitureType.Birch, cell, step - 1)) {
                            TryAddTree(trees, FurnitureType.YoungTree, cell, step - 1);
                        }
                    }
                }
            }
        }

        private void AddTreeRow(List<Vector2Int> trees, List<Vector2> points, float aside, float step, float chance) {
            float length = CityCurve.GetLength(points);
            foreach (int side in new[] { -1, 1 }) {
                FurnitureType main = ChooseTree();
                for (float along = _random.Range(2f, step); along < length; along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(points, along);
                    Vector2Int cell = Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * (side * aside));
                    if (_random.Chance(chance)) {
                        TryAddTree(trees, _random.Chance(0.75f) ? main : ChooseTree(), cell, step * 0.7f);
                    }
                }
            }
        }

        private bool TryAddTree(List<Vector2Int> trees, FurnitureType type, Vector2Int cell, float distance) {
            if (trees.Any(t => (t - cell).sqrMagnitude < distance * distance)) {
                return false;
            }

            int view = ChooseTreeView(type, cell);
            if (view == NoView || IsCovering(cell, GetCrown(type, view, cell)) || IsNearBorder(type, view, cell) || IsNearRoof(type, view, cell)) {
                return false;
            }

            FurniturePlan twin = _plan.Objects.Where(o => o.Type == type && o.View == view).OrderBy(o => (o.Position - cell).sqrMagnitude).FirstOrDefault();

            FurniturePlan tree = new() { Type = type, Position = cell, View = view, IsMirrored = twin != null ? !twin.IsMirrored : _random.Chance(0.5f) };
            if (!_plan.IsFree(tree.Footprint)) {
                return false;
            }

            _plan.AddObject(tree);
            trees.Add(cell);
            return true;
        }

        // Рядом одинаковых рисунков нет. На частных участках больше всего яблонь
        private int ChooseTreeView(FurnitureType type, Vector2Int cell) {
            const int sameDistance = 20, bigDistance = 48, appleDistance = 14;
            if (type == FurnitureType.YoungTree) {
                return 0;
            }

            PlacedHouse owner = type == FurnitureType.RegularTree ? _plan.Houses.FirstOrDefault(h => h.Plot.Contains(cell)) : null;
            bool isPlot = owner?.Plan.IsPrivate ?? false, isApple = owner != null && _random.Chance(0.65f);
            List<int> views = Enumerable.Range(isApple ? BigTreeViews : 0, type == FurnitureType.Birch ? BirchViews : BigTreeViews).OrderBy(_ => _random.Next()).ToList();
            int best = views.OrderByDescending(v => GetTwinDistance(type, v, cell, sameDistance)).First();
            if (!isPlot || !isApple && GetTwinDistance(type, best, cell, bigDistance) >= bigDistance) {
                return best;
            }

            // Рядом с домом двойники заметнее всего: лучше без дерева, чем второе такое же
            int apple = Enumerable.Range(BigTreeViews, BigTreeViews).OrderByDescending(v => GetTwinDistance(type, v, cell, bigDistance)).First();
            return GetTwinDistance(type, apple, cell, bigDistance) >= appleDistance ? apple : NoView;
        }

        private float GetTwinDistance(FurnitureType type, int view, Vector2Int cell, int limit) {
            return _plan.Objects.Where(o => o.Type == type && o.View == view).Select(o => Mathf.Min((o.Position - cell).magnitude, limit)).DefaultIfEmpty(limit).Min();
        }

        // Край крыши не режет ни корни, ни вытоптанный круг
        private bool IsNearRoof(FurnitureType type, int view, Vector2Int cell) {
            int aside = type == FurnitureType.RegularTree && view < BigTreeViews ? 5 : 3, width = FurnitureShapes.Get(type).Width;
            return _plan.Houses.Any(h => new RectInt(h.Drawn.xMin - aside - width + 1, h.Drawn.yMin, h.Drawn.width + 2 * aside + width - 1, h.Drawn.height).Contains(cell));
        }

        // Ствол не врастает в изгородь и забор, вытоптанное под ним не выходит за них, а крона не закрывает изгородь
        private bool IsNearBorder(FurnitureType type, int view, Vector2Int cell) {
            bool isWide = type == FurnitureType.RegularTree && view < BigTreeViews;
            int aside = isWide ? 4 : 3, up = isWide ? 3 : 2;
            int width = FurnitureShapes.Get(type).Width;
            RectInt ground = new(cell.x - aside, cell.y - up, width + 2 * aside, 2 * up + 2);
            const int crownBottom = 5;
            RectInt crown = GetCrown(type, view, cell);
            crown = new RectInt(crown.xMin + 1, cell.y + crownBottom, crown.width - 2, crown.height - crownBottom);
            return _plan.Fences.Any(f => f.Area.Overlaps(ground)) || _plan.Objects.Any(o => o.Type == FurnitureType.Bush && (o.Footprint.Overlaps(ground) || o.Footprint.Overlaps(crown)));
        }
        public static RectInt GetCrown(FurnitureType type, int view, Vector2Int cell) => type switch {
            FurnitureType.Birch => new RectInt(cell.x - 3, cell.y, 7, 18),
            FurnitureType.YoungTree => new RectInt(cell.x - 2, cell.y, 5, 9),
            _ => view < BigTreeViews ? new RectInt(cell.x - 5, cell.y, 12, 14) : new RectInt(cell.x - 3, cell.y, 8, 9)
        };

        private bool IsCovering(Vector2Int cell, RectInt crown) {
            // Кроной не закрывают тропу, а стволом не жмутся к бордюру и сушилке
            const int maxOnTrail = 6, toRoad = 3, toRope = 4;
            RectInt nearTrunk = new(cell.x - toRoad, cell.y - toRoad, 2 * toRoad + 1, toRoad), aroundRope = new(cell.x - toRope, cell.y - toRope - 4, 2 * toRope + 1, 2 * toRope + 4);
            if (nearTrunk.GetCells().Any(_plan.RoadCells.Contains) || _plan.Objects.Any(o => o.Type == FurnitureType.Clothesline && o.Footprint.Overlaps(aroundRope)) || _wideTrails.Count(p => crown.Contains(p)) > maxOnTrail) {
                return true;
            }

            RectInt trunk = new(cell.x - 1, cell.y - 1, 4, 4), behind = new(crown.xMin, cell.y - 1, crown.width, TrunkHeight);
            return !_plan.IsFree(trunk) || _plan.Playgrounds.Any(crown.Overlaps) || _plan.Grounds.Any(crown.Overlaps) || _plan.Objects.Any(o => o.Type is FurnitureType.CarSedan or FurnitureType.CarHatchback or FurnitureType.Clothesline or FurnitureType.Tyres or FurnitureType.VegetableBed or FurnitureType.Mailbox && crown.Overlaps(o.Footprint)) || _plan.Pavilions.Any(p => crown.Overlaps(p.Drawn)) || crown.GetCells().Any(c => _plan.RoadCells.Contains(c)) || _plan.Houses.Any(h => crown.Overlaps(GetFacade(h)) || crown.Overlaps(GetRoof(h)) || GetPorches(h).Any(crown.Overlaps)) ||
                   _plan.Objects.Any(o => o.Type != FurnitureType.Bush && o.Footprint.Overlaps(behind));
        }

        private static RectInt GetFacade(PlacedHouse house) {
            int front = house.Plan.IsApartments || house.Plan.IsPublic ? EntrancesDepth : house.Plan.IsUtility ? UtilityFront : 1;
            return new RectInt(house.Area.xMin, house.Area.yMin - front, house.Area.width, PlacedHouse.RoofHeight + house.Lift + front);
        }

        // Входные тамбуры дома, стоящего к нам торцом
        private static IEnumerable<RectInt> GetPorches(PlacedHouse house) {
            return !house.Plan.IsEndOn ? Enumerable.Empty<RectInt>()
                : house.Plan.GetBlocks().Skip(1).Select(b => new RectInt(b.xMin + house.Position.x - 1, b.yMin + house.Position.y - EntrancesDepth, b.width + 2, b.height + PlacedHouse.RoofHeight + EntrancesDepth));
        }

        private static RectInt GetRoof(PlacedHouse house) {
            RectInt drawn = house.Drawn;
            // У стены в несколько этажей дерево росло бы прямо из неё
            if (house.Plan.IsApartments || house.Plan.IsPublic) {
                return drawn;
            }

            return new RectInt(drawn.xMin + CrownOverRoof, drawn.yMin, drawn.width - 2 * CrownOverRoof, drawn.height);
        }
    }
}
