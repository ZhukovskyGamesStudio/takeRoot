using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Одна нарезка города и чего она стоит: что разрезано и насколько клетки разные
    public class CityCut {
        public readonly CityCutKind Kind;

        // Номер вылазки в каждой клетке CityGround, ноль — туда не попасть
        public readonly int[] Cells;
        public readonly int CutApartments, Apartments, CutHouses, CutYards, Yards, Houses;

        // Магазины, которые смотрят на улицу чужой клетки
        public readonly int ForeignShops, Shops;

        // Метры улиц, у которых стороны в разных клетках, и сколько раз улицу перерезало поперёк
        public readonly float SplitStreets, Streets;
        public readonly int CrossCuts;

        // Гектары клеток, где кто-то живёт, и прямоугольников вокруг них
        public readonly List<float> Areas, Windows;

        private readonly CityPlan _plan;

        public CityCut(CityPlan plan, CityCutKind kind, int[] cells) {
            _plan = plan;
            Kind = kind;
            Cells = cells;
            List<CityBuilding> houses = plan.Buildings.Where(b => b.Residents > 0).ToList();
            Houses = houses.Count;
            CutHouses = houses.Count(b => IsCut(b.Area.GetCells().Select(c => (Vector2)c + Vector2.one / 2f), 0.03f));
            Apartments = houses.Count(CityCells.IsApartments);
            CutApartments = houses.Where(CityCells.IsApartments).Count(b => IsCut(b.Area.GetCells().Select(c => (Vector2)c + Vector2.one / 2f), 0.03f));
            List<CityBlock> yards = plan.Blocks.Where(b => b.Core != null).ToList();
            Yards = yards.Count;
            CutYards = yards.Count(b => IsCut(GetPoints(b.Core), 0.05f));
            List<CityBuilding> shops = houses.Where(b => b.HasShop && b.Shops != null).ToList();
            Shops = shops.Count;
            ForeignShops = shops.Count(IsShopForeign);
            foreach (CityStreet street in plan.Streets.Where(s => s.Points.Count > 1)) {
                MeasureStreet(street, ref SplitStreets, ref Streets, ref CrossCuts);
            }

            HashSet<int> lived = houses.Select(b => Get(b.Area.center)).Where(c => c > 0).ToHashSet();
            (Areas, Windows) = Measure(lived);
        }

        public int Get(Vector2 point) => _plan.Ground.Contains(point) ? Cells[_plan.Ground.GetIndex(point)] : 0;

        private bool IsCut(IEnumerable<Vector2> points, float share) {
            List<int> counts = points.Select(Get).Where(c => c > 0).GroupBy(c => c).Select(g => g.Count()).ToList();
            return counts.Count > 1 && counts.Sum() - counts.Max() > counts.Sum() * share;
        }

        private static IEnumerable<Vector2> GetPoints(List<Vector2> outline) {
            const float step = 3f;
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(outline);
            for (float y = min.y; y < max.y; y += step) {
                for (float x = min.x; x < max.x; x += step) {
                    if (CityCurve.IsInside(outline, new Vector2(x, y))) {
                        yield return new Vector2(x, y);
                    }
                }
            }
        }

        // Покупатели ходят по середине улицы: смотрим, чья она
        private bool IsShopForeign(CityBuilding house) {
            const float reach = 50f;
            Vector2 normal = BlockEdge.GetNormal(house.Shops.Value), wall = house.Area.center + Vector2.Scale(normal, house.Area.size) / 2f;
            for (float along = 0f; along < reach; along++) {
                if (_plan.Ground.Has(wall + normal * along, GroundFlags.Street)) {
                    return Get(wall + normal * (along + 6f)) != Get(house.Area.center);
                }
            }

            return false;
        }

        private void MeasureStreet(CityStreet street, ref float split, ref float all, ref int crossCuts) {
            const float step = 5f;
            CityWalk walk = new(street.Points);
            int previous = 0;
            for (float along = step; along < walk.Length - step; along += step) {
                (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                Vector2 aside = Vector2.Perpendicular(direction) * (street.Width / 2f + 3f);
                int left = Get(point + aside), right = Get(point - aside), middle = Get(point + aside * 0.3f);
                if (left == 0 && right == 0) {
                    previous = 0;
                    continue;
                }

                all += step;
                split += left != right && left > 0 && right > 0 ? step : 0f;
                crossCuts += left == right && previous > 0 && middle != previous ? 1 : 0;
                previous = left == right ? middle : 0;
            }
        }

        private (List<float>, List<float>) Measure(HashSet<int> lived) {
            const float hectares = CityGround.CellSize * CityGround.CellSize / 10000f;
            Dictionary<int, (int count, int left, int right, int bottom, int top)> found = new();
            int width = _plan.Ground.Width;
            for (int i = 0; i < Cells.Length; i++) {
                if (Cells[i] > 0 && lived.Contains(Cells[i])) {
                    int x = i % width, y = i / width;
                    (int count, int left, int right, int bottom, int top) = found.GetValueOrDefault(Cells[i], (0, x, x, y, y));
                    found[Cells[i]] = (count + 1, Mathf.Min(left, x), Mathf.Max(right, x), bottom, y);
                }
            }

            return (found.Values.Select(f => f.count * hectares).OrderBy(a => a).ToList(), found.Values.Select(f => (f.right - f.left + 1) * (f.top - f.bottom + 1) * hectares).OrderBy(a => a).ToList());
        }
    }
}
