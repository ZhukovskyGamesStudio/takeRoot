using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // В старом центре между тротуаром и стеной дома газона нет: плитка доходит до самых витрин. Кладётся после дворов, уже стоящие клумбы и лавки остаются на ней
    public class CenterPavingPlanner {
        private const int Deepest = 20, Aside = 2;

        private readonly DistrictPlan _plan;

        public CenterPavingPlanner(DistrictPlan plan) => _plan = plan;

        public void PlanAll() {
            List<PlacedHouse> houses = _plan.Houses.Where(h => h.Plan.IsApartments || h.Plan.IsShop).ToList();
            foreach (RoadLine road in _plan.Roads.Where(r => r.IsCentral).ToList()) {
                foreach (PlacedHouse house in houses) {
                    PaveBetween(road, house);
                }
            }
        }

        private void PaveBetween(RoadLine road, PlacedHouse house) {
            const float under = 1f, slant = 0.2f;
            RectInt wall = house.Area, drawn = house.Drawn;
            (float distance, float along) = CityCurve.GetNearest(road.Points, wall.center);
            (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
            if (Mathf.Min(Mathf.Abs(direction.x), Mathf.Abs(direction.y)) > slant || distance > road.Reach + Deepest + Mathf.Max(wall.width, drawn.height)) {
                return;
            }

            Rect area = Mathf.Abs(direction.y) > Mathf.Abs(direction.x)
                ? point.x < wall.xMin ? Rect.MinMaxRect(point.x + road.Reach - under, wall.yMin, wall.xMin, wall.yMax) : Rect.MinMaxRect(wall.xMax, wall.yMin, point.x - road.Reach + under, wall.yMax)
                : point.y < wall.yMin ? Rect.MinMaxRect(wall.xMin, point.y + road.Reach - under, wall.xMax, wall.yMin) : Rect.MinMaxRect(wall.xMin, drawn.yMax - under, wall.xMax, point.y - road.Reach + under);
            bool isBeside = Mathf.Abs(direction.y) > Mathf.Abs(direction.x);
            float depth = isBeside ? area.width : area.height;
            if (depth <= under || depth > Deepest || IsBlocked(area) || !IsAtSidewalk(area, point, isBeside)) {
                return;
            }

            // Полосы вдоль дома: их концы ровные, а края спрятаны под стеной и тротуаром
            if (isBeside) {
                _plan.Pave(new Vector2(area.center.x, area.yMin - Aside), new Vector2(area.center.x, area.yMax), Vector2.right, depth / 2f);
            } else {
                _plan.Pave(new Vector2(area.xMin - Aside, area.center.y), new Vector2(area.xMax + Aside, area.center.y), Vector2.up, depth / 2f);
            }
        }

        // Плитка доходит до самого тротуара. Иначе она лежала бы полосой посреди газона
        private bool IsAtSidewalk(Rect area, Vector2 street, bool isBeside) {
            const float beyond = 1.5f;
            float edge = isBeside ? street.x < area.center.x ? area.xMin - beyond : area.xMax + beyond : street.y < area.center.y ? area.yMin - beyond : area.yMax + beyond;
            return new[] { 0.2f, 0.5f, 0.8f }.All(part => {
                Vector2Int cell = Vector2Int.RoundToInt(isBeside ? new Vector2(edge, Mathf.Lerp(area.yMin, area.yMax, part)) : new Vector2(Mathf.Lerp(area.xMin, area.xMax, part), edge));
                return !_plan.Area.Contains(cell) || _plan.RoadCells.Contains(cell);
            });
        }

        // Между ними проезд, другой дом или площадка
        private bool IsBlocked(Rect area) {
            RectInt inner = new() { min = Vector2Int.CeilToInt(area.min + Vector2.one * 2f), max = Vector2Int.FloorToInt(area.max - Vector2.one * 2f) };
            return inner.width > 0 && inner.height > 0 && (_plan.Houses.Any(h => h.Drawn.Overlaps(inner)) || _plan.Playgrounds.Concat(_plan.Lots).Concat(_plan.Gardens).Any(inner.Overlaps) || _plan.Roads.Any(r => !r.HasSidewalks && r.IsPaved && r.Points.Any(p => inner.Contains(Vector2Int.RoundToInt(p)))) || inner.GetCells().Count(_plan.RoadCells.Contains) > inner.width * inner.height / 10);
        }
    }
}
