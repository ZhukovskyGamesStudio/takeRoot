using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Кусок магистрали под одной улицей или своей дорогой, пока его не соединили с соседними
    public class StreetMain {
        public RoadLine Road;
        public List<Vector2> Points;

        // Начало и конец обрезаны краем карты: сеть идёт дальше по городу
        public bool IsStartOutside, IsEndOutside;

        // Город подаёт отсюда
        public bool IsFedAtStart, IsFedAtEnd, IsTrunk;

        // Куски линии внутри карты. Точка на самом краю остаётся на нём
        public static List<StreetMain> Cut(List<Vector2> points, RectInt area) {
            List<StreetMain> parts = new();
            Vector2 min = area.min, max = area.max - Vector2.one;
            StreetMain part = null;
            for (int i = 1; i < points.Count; i++) {
                if (!TryClip(points[i - 1], points[i], min, max, out float from, out float to)) {
                    part = null;
                    continue;
                }

                Vector2 start = Vector2.Lerp(points[i - 1], points[i], from), end = Vector2.Lerp(points[i - 1], points[i], to);
                if (part == null) {
                    parts.Add(part = new StreetMain { Points = new List<Vector2> { start }, IsStartOutside = from > 0f });
                }

                part.Points.Add(end);
                if (to < 1f) {
                    part.IsEndOutside = true;
                    part = null;
                }
            }

            return parts.Where(p => CityCurve.GetLength(p.Points) > 1f).ToList();
        }

        private static bool TryClip(Vector2 a, Vector2 b, Vector2 min, Vector2 max, out float from, out float to) {
            (from, to) = (0f, 1f);
            Vector2 way = b - a;
            foreach ((float start, float step, float low, float high) in new[] { (a.x, way.x, min.x, max.x), (a.y, way.y, min.y, max.y) }) {
                if (Mathf.Abs(step) < 0.0001f) {
                    if (start < low || start > high) {
                        return false;
                    }

                    continue;
                }

                float enter = (low - start) / step, leave = (high - start) / step;
                from = Mathf.Max(from, Mathf.Min(enter, leave));
                to = Mathf.Min(to, Mathf.Max(enter, leave));
            }

            return from < to;
        }

        // Ближайшая улица, считая только то, что внутри клетки: под чужой трубу не проложить
        public static RoadLine FindStreet(DistrictPlan plan, Vector2 place) {
            const float shortest = 20f;
            return plan.Roads.Where(r => r.IsStreet && !r.IsTrack).SelectMany(r => Cut(r.Points, plan.Area).Where(p => CityCurve.GetLength(p.Points) > shortest).Select(p => (road: r, CityCurve.GetNearest(p.Points, place).distance)))
                .OrderBy(p => p.distance).FirstOrDefault().road;
        }
    }
}
