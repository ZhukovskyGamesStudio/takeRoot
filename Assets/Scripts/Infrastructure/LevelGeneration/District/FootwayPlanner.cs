using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Тротуар вдоль проезда: от дорожки у подъездов до улицы пешком не по асфальту
    public class FootwayPlanner {
        // Продолжает дорожку у подъездов: от неё до середины проезда столько же
        public const float ToDrive = 5.15f;

        private const float Shortest = 4f, Contact = 3f;

        // Тротуар, который идёт рядом с границей клетки с той стороны, заходит сюда краем
        private const int Outside = 3;
        private const float HalfWidth = CommonGroundPlanner.FootwayHalfWidth;

        private readonly DistrictPlan _plan;

        // Здания вокруг клетки: тротуар у самой границы решается по обе стороны одинаково
        private readonly List<RectInt> _buildings;

        public FootwayPlanner(DistrictPlan plan, List<RectInt> buildings) {
            _plan = plan;
            _buildings = buildings;
        }

        public void PlanAll() {
            foreach (RoadLine drive in _plan.Roads.Where(r => r.IsDrive && !r.IsPocket).ToList()) {
                foreach (int side in new[] { 1, -1 }) {
                    AddAlong(Shift(drive.Points, side * ToDrive));
                }
            }

            CutCorners();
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
            bool isBroken = true, isFromBorder = false;
            TrailLine last = null;
            // Где в последний раз было занято и где стало занято впервые после границы клетки
            float lastBroken = 0f, firstBroken = 0f;
            List<(List<Vector2> way, TrailLine from, TrailLine to)> ways = new();
            for (float along = 0f; along <= length; along++) {
                Vector2 point = CityCurve.GetPoint(line, along).point;
                Vector2? trail = null;
                TrailLine met = FindTrail(point);
                if (met != null && FindCrossing(line, along, met) is { } crossing) {
                    // Дорожка от подъезда пересекает тротуар: стык точно на пересечении, и тротуар нигде не сужается
                    for (float before = along; before < crossing; before++) {
                        Check(before);
                    }

                    along = crossing;
                    trail = point = CityCurve.GetPoint(line, along).point;
                } else if (met != null) {
                    trail = CityCurve.GetPoint(met.Points, CityCurve.GetNearest(met.Points, point).along).point;
                }

                if (trail == null && !IsEnd(point)) {
                    Check(along);
                    continue;
                }

                bool isBorder = IsOutside(point);
                if (isBroken && along > 0f) {
                    // По ту сторону границы тротуар идёт до неё, даже если здесь он упирается в дом или стоянку
                    if (isFromBorder && from != null && firstBroken - start > Shortest) {
                        ways.Add((CityCurve.Cut(line, start, firstBroken - 1f), null, null));
                    }

                    if (isBorder && along - lastBroken > Shortest) {
                        ways.Add((CityCurve.Cut(line, lastBroken + 1f, along), null, null));
                    }
                }

                if (from is { } first && !isBroken && along - start > Shortest) {
                    List<Vector2> way = CityCurve.Cut(line, start, along);
                    way.Insert(0, first);
                    way.Add(trail ?? point);
                    if (isBorder || isFromBorder || IsAtBorder(way) || !IsDouble(way)) {
                        ways.Add((way, last, met));
                    }
                }

                (from, start, isBroken, isFromBorder, last) = (trail ?? point, along, false, isBorder, met);
            }

            void Check(float at) {
                if (IsClear(CityCurve.GetPoint(line, at).point)) {
                    return;
                }

                firstBroken = isBroken ? firstBroken : at;
                lastBroken = at;
                isBroken = true;
            }

            foreach ((List<Vector2> way, TrailLine first, TrailLine second) in ways) {
                CutTail(first, way[0]);
                CutTail(second, way[^1]);
                AddFootway(way);
            }
        }

        // Два проезда сошлись наискосок, и скругление асфальта съедает угол тротуара: угол срезается по газону
        private void CutCorners() {
            const float near = 3.5f, leg = 4f, sharpest = -0.2f, straight = -0.97f;
            List<TrailLine> footways = _plan.Trails.Where(t => t.IsAtKerb).ToList();
            foreach (TrailLine footway in footways) {
                float length = CityCurve.GetLength(footway.Points);
                foreach (bool isStart in new[] { true, false }) {
                    Vector2 end = isStart ? footway.Points[0] : footway.Points[^1], from = CityCurve.GetPoint(footway.Points, isStart ? leg : length - leg).point;
                    foreach (TrailLine other in footways.Where(t => t != footway && CityCurve.IsNear(t.Points, end, near))) {
                        float along = CityCurve.GetNearest(other.Points, end).along, whole = CityCurve.GetLength(other.Points);
                        foreach (float target in new[] { along - leg, along + leg }.Where(a => a >= 0f && a <= whole)) {
                            Vector2 to = CityCurve.GetPoint(other.Points, target).point;
                            float turn = Vector2.Dot((from - end).normalized, (to - end).normalized);
                            if (turn < sharpest && turn > straight && IsClear(Vector2.Lerp(from, to, 0.5f))) {
                                AddFootway(new List<Vector2> { from, to });
                            }
                        }
                    }
                }
            }
        }

        private void AddFootway(List<Vector2> way) {
            _plan.AddTrail(way, HalfWidth, true);
            _plan.Trails[^1].IsAtKerb = true;
            _plan.Paths.UnionWith(_plan.Trails[^1].GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
        }

        // Рядом у стены уже идёт дорожка этого же дома
        private bool IsDouble(List<Vector2> way) {
            const float beside = 9f, step = 2f, most = 0.4f;
            int count = Mathf.Max(1, Mathf.FloorToInt(CityCurve.GetLength(way) / step));
            return Enumerable.Range(0, count).Count(i => _plan.Trails.Any(t => t.IsPaved && CityCurve.IsNear(t.Points, CityCurve.GetPoint(way, (i + 0.5f) * step).point, beside))) > Mathf.Max(count * most, 2f * beside / step);
        }

        private TrailLine FindTrail(Vector2 point) => _plan.Trails.Find(t => t.IsPaved && CityCurve.IsNear(t.Points, point, Contact));

        // Где тротуар пересекает дорожку, если пересекает
        private static float? FindCrossing(List<Vector2> line, float along, TrailLine trail) {
            const float step = 0.25f, crossed = 0.3f;
            float best = crossed, length = CityCurve.GetLength(line);
            float? found = null;
            for (float ahead = 0f; ahead <= 3f * Contact && along + ahead <= length; ahead += step) {
                float distance = CityCurve.GetNearest(trail.Points, CityCurve.GetPoint(line, along + ahead).point).distance;
                if (distance < best) {
                    (best, found) = (distance, along + ahead);
                }
            }

            return found;
        }

        // Дорожка кончается на тротуаре, а не тянется дальше по дуге до асфальта
        private static void CutTail(TrailLine trail, Vector2 joint) {
            const float onTrail = 0.4f, longest = 12f, shortest = 2f;
            if (trail == null || trail.IsAtKerb) {
                return;
            }

            (float distance, float along) = CityCurve.GetNearest(trail.Points, joint);
            float inner = along - trail.HalfWidth + HalfWidth, tail = CityCurve.GetLength(trail.Points) - along;
            if (distance < onTrail && tail > 0f && tail < longest && inner > shortest) {
                trail.Points = CityCurve.Cut(trail.Points, 0f, inner);
            }
        }

        // Уже на тротуаре улицы или за краем клетки
        private bool IsEnd(Vector2 point) => IsOutside(point) || _plan.Roads.Any(r => r.HasSidewalks && CityCurve.IsNear(r.Points, point, r.Reach - r.Sidewalk / 2f));

        private bool IsOutside(Vector2 point) => !GetWider(Outside).Contains(Vector2Int.RoundToInt(point));

        private bool IsAtBorder(List<Vector2> way) => way.Any(p => !GetWider(-Outside).Contains(Vector2Int.RoundToInt(p)));

        private RectInt GetWider(int by) => new(_plan.Area.position - Vector2Int.one * by, _plan.Area.size + 2 * by * Vector2Int.one);

        // Через чужой проезд и въезд на стоянку перейти можно, через карман с машинами нельзя. За краем клетки проверять нечего
        private bool IsClear(Vector2 point) {
            RectInt cells = new(Vector2Int.RoundToInt(point) - Vector2Int.one, Vector2Int.one * 3);
            return cells.GetCells().All(c => _plan.Area.Contains(c) ? _plan.IsWalkable(c) : !_buildings.Any(b => b.Contains(c))) && !_plan.Lots.Any(cells.Overlaps) && !_plan.Roads.Any(r => r.IsPocket && r.Width != CourtyardPlanner.DriveWidth && CityCurve.IsNear(r.Points, point, r.Width / 2f + HalfWidth));
        }
    }
}
