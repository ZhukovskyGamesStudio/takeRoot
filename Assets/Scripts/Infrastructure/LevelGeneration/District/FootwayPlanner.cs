using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Тротуар вдоль проезда: от дорожки у подъездов до улицы пешком не по асфальту
    public class FootwayPlanner {
        // Продолжает дорожку у подъездов: от неё до середины проезда столько же
        private const float ToDrive = 5.15f;

        private const float Shortest = 4f;
        private const float HalfWidth = CommonGroundPlanner.FootwayHalfWidth;

        private readonly DistrictPlan _plan;

        public FootwayPlanner(DistrictPlan plan) => _plan = plan;

        public void PlanAll() {
            foreach (RoadLine drive in _plan.Roads.Where(r => r.IsDrive && !r.IsPocket).ToList()) {
                foreach (int side in new[] { 1, -1 }) {
                    AddAlong(Shift(drive.Points, side * ToDrive));
                }
            }
        }

        // На прямом углу дорожка тоже поворачивает углом, а не срезает его по асфальту
        private static List<Vector2> Shift(List<Vector2> points, float aside) {
            const float sharpest = 0.35f;
            List<Vector2> shifted = new();
            for (int i = 0; i < points.Count; i++) {
                Vector2 before = i > 0 ? (points[i] - points[i - 1]).normalized : (points[1] - points[0]).normalized;
                Vector2 after = i < points.Count - 1 ? (points[i + 1] - points[i]).normalized : before;
                Vector2 normal = Vector2.Perpendicular(before + after).normalized;
                shifted.Add(points[i] + normal * (aside / Mathf.Max(sharpest, Vector2.Dot(normal, Vector2.Perpendicular(before)))));
            }

            return shifted;
        }

        // Куски между соседними дорожками, а с краю — до тротуара улицы или до границы клетки
        private void AddAlong(List<Vector2> line) {
            float length = CityCurve.GetLength(line), start = 0f;
            Vector2? from = null;
            bool isFromTrail = false, isBroken = true;
            List<List<Vector2>> ways = new();
            for (float along = 0f; along <= length; along++) {
                Vector2 point = CityCurve.GetPoint(line, along).point;
                Vector2? trail = FindTrail(point);
                if (trail == null && !IsEnd(point)) {
                    isBroken |= !IsClear(point);
                    continue;
                }

                if (from is { } first && !isBroken && along - start > Shortest && (trail != null || isFromTrail)) {
                    List<Vector2> way = CityCurve.Cut(line, start, along);
                    way.Insert(0, first);
                    way.Add(trail ?? point);
                    if (!IsDouble(way)) {
                        ways.Add(way);
                    }
                }

                (from, isFromTrail, start, isBroken) = (trail ?? point, trail != null, along, false);
            }

            foreach (List<Vector2> way in ways) {
                _plan.AddTrail(way, HalfWidth, true);
                _plan.Trails[^1].IsAtKerb = true;
                _plan.Paths.UnionWith(_plan.Trails[^1].GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
            }
        }

        // Рядом у стены уже идёт дорожка этого же дома
        private bool IsDouble(List<Vector2> way) {
            const float beside = 9f, step = 2f, most = 0.4f;
            int count = Mathf.Max(1, Mathf.FloorToInt(CityCurve.GetLength(way) / step));
            return Enumerable.Range(0, count).Count(i => _plan.Trails.Any(t => t.IsPaved && CityCurve.IsNear(t.Points, CityCurve.GetPoint(way, (i + 0.5f) * step).point, beside))) > Mathf.Max(count * most, 2f * beside / step);
        }

        private Vector2? FindTrail(Vector2 point) {
            const float contact = 3f;
            TrailLine trail = _plan.Trails.Find(t => t.IsPaved && CityCurve.IsNear(t.Points, point, contact));
            return trail == null ? null : CityCurve.GetPoint(trail.Points, CityCurve.GetNearest(trail.Points, point).along).point;
        }

        // Уже на тротуаре улицы или за краем клетки
        private bool IsEnd(Vector2 point) => !_plan.Area.Contains(Vector2Int.RoundToInt(point)) || _plan.Roads.Any(r => r.HasSidewalks && CityCurve.IsNear(r.Points, point, r.Reach - r.Sidewalk / 2f));

        // Через чужой проезд и въезд на стоянку перейти можно, через карман с машинами нельзя. За краем клетки проверять нечего
        private bool IsClear(Vector2 point) {
            RectInt cells = new(Vector2Int.RoundToInt(point) - Vector2Int.one, Vector2Int.one * 3);
            return cells.GetCells().All(c => !_plan.Area.Contains(c) || _plan.IsWalkable(c)) && !_plan.Lots.Any(cells.Overlaps) && !_plan.Roads.Any(r => r.IsPocket && r.Width != CourtyardPlanner.DriveWidth && CityCurve.IsNear(r.Points, point, r.Width / 2f + HalfWidth));
        }
    }
}
