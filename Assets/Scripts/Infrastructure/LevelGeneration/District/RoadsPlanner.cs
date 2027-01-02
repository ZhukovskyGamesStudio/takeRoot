using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Улицы и проезды города в окне вокруг куска. Они одни и те же для всех кусков, которые на них смотрят
    public class RoadsPlanner {
        private const int Tiles = CityCells.TilesPerMeter;
        private readonly DistrictPlan _plan;

        public RoadsPlanner(DistrictPlan plan) => _plan = plan;

        public void AddAll(CityPlan city) {
            const int margin = 32;
            Vector2Int corner = _plan.Origin / Tiles - Vector2Int.one * margin;
            RectInt near = new(corner, _plan.Area.size / Tiles + 2 * margin * Vector2Int.one);
            for (int i = 0; i < city.Streets.Count; i++) {
                CityStreet street = city.Streets[i];
                if (street.Points.Count < 2 || !IsNear(street.Points, near)) {
                    continue;
                }

                RoadLine road = StreetProfile.Create(street);
                road.Pattern = i + 1;
                road.Points = CutToArea(street.Points.Select(_plan.ToLocal).ToList(), out road.Skipped);
                _plan.Roads.Add(road);
            }

            foreach (CityDrive drive in city.Drives.Where(d => d.Points.Count > 1 && IsNear(d.Points, near))) {
                _plan.Roads.Add(new RoadLine { Drive = drive, Points = drive.Points.Select(_plan.ToLocal).ToList(), Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsCourt = true });
            }

            foreach (RoadLine road in _plan.Roads) {
                if (!road.HasMarking && !road.IsCourt) {
                    EndAtPavedRoad(road);
                    road.Points.Reverse();
                    EndAtPavedRoad(road);
                    road.Points.Reverse();
                }

                AddRoadCells(road);
            }
        }

        // Улица тянется через весь город, а нужен только кусок у этой клетки
        private List<Vector2> CutToArea(List<Vector2> points, out int skipped) {
            const int margin = 80;
            skipped = 0;
            RectInt area = new(_plan.Area.position - Vector2Int.one * margin, _plan.Area.size + Vector2Int.one * (2 * margin));
            int first = points.FindIndex(p => area.Contains(Vector2Int.FloorToInt(p))), last = points.FindLastIndex(p => area.Contains(Vector2Int.FloorToInt(p)));
            if (first < 0) {
                return points;
            }

            // Начало сдвигается целыми периодами разметки и узоров
            List<Vector2> rest = points.GetRange(0, Mathf.Min(points.Count - 1, last + 1) + 1);
            skipped = Mathf.FloorToInt(CityCurve.GetLength(rest.GetRange(0, Mathf.Max(0, first - 1) + 1)) / RoadLine.PatternPeriod) * RoadLine.PatternPeriod;
            return skipped == 0 ? rest : CityCurve.Cut(rest, skipped, CityCurve.GetLength(rest));
        }

        private static bool IsNear(List<Vector2> points, RectInt area) {
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(points);
            return min.x <= area.xMax && max.x >= area.xMin && min.y <= area.yMax && max.y >= area.yMin;
        }

        // Проезд, который на карте чуть проскочил улицу, кончается на её середине, а не тупиком на той стороне
        private void EndAtPavedRoad(RoadLine road) {
            const float maxOvershoot = 6f;
            float length = CityCurve.GetLength(road.Points);
            foreach (RoadLine paved in _plan.Roads.Where(r => r != road && r.IsPaved && !r.IsCourt)) {
                float tail = paved.Reach + maxOvershoot;
                if (length < tail * 2f || CityCurve.GetNearest(paved.Points, road.Points[^1]).distance > tail) {
                    continue;
                }

                for (float back = 1f; back < tail * 2f; back++) {
                    Vector2 point = CityCurve.GetPoint(road.Points, length - back).point;
                    if (CityCurve.GetNearest(paved.Points, point).distance > 1f) {
                        continue;
                    }

                    float along = 0f;
                    int kept = 1;
                    while (kept < road.Points.Count && along + Vector2.Distance(road.Points[kept - 1], road.Points[kept]) < length - back) {
                        along += Vector2.Distance(road.Points[kept - 1], road.Points[kept]);
                        kept++;
                    }

                    road.Points.RemoveRange(kept, road.Points.Count - kept);
                    road.Points.Add(point);
                    return;
                }
            }
        }

        public void Add(RoadLine road) {
            _plan.Roads.Add(road);
            AddRoadCells(road);
        }

        private void AddRoadCells(RoadLine road) {
            // Запас на то, что клетка больше точки
            float reach = road.Reach + 0.7f;
            if (road.IsDrive) {
                // У проезда прямые торцы, их углы дальше от середины
                Vector2 corner = Vector2.one * (road.Width / 2f + 1f);
                foreach (Vector2 end in new[] { road.Points[0], road.Points[^1] }) {
                    RectInt square = new() { min = Vector2Int.CeilToInt(end - corner), max = Vector2Int.FloorToInt(end + corner) + Vector2Int.one };
                    // ClampToBounds перенёс бы на край клетки торец, который целиком за ней
                    _plan.RoadCells.UnionWith(square.GetCells().Where(_plan.Area.Contains));
                }
            }

            for (int i = 1; i < road.Points.Count; i++) {
                Vector2 from = road.Points[i - 1], along = road.Points[i] - from;
                Vector2 min = Vector2.Min(from, from + along) - Vector2.one * reach, max = Vector2.Max(from, from + along) + Vector2.one * reach;
                RectInt cells = new() { min = Vector2Int.FloorToInt(min), max = Vector2Int.CeilToInt(max) };
                cells.ClampToBounds(_plan.Area);
                foreach (Vector2Int cell in cells.GetCells()) {
                    float part = Mathf.Clamp01(Vector2.Dot(cell - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
                    if ((from + along * part - cell).sqrMagnitude < reach * reach) {
                        _plan.RoadCells.Add(cell);
                    }
                }
            }
        }
    }
}
