using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    public static class CityCurve {
        public static float GetLength(List<Vector2> points) {
            float length = 0f;
            for (int i = 1; i < points.Count; i++) {
                length += Vector2.Distance(points[i - 1], points[i]);
            }

            return length;
        }

        // Точка и направление на расстоянии along от начала
        public static (Vector2 point, Vector2 direction) GetPoint(List<Vector2> points, float along) {
            Vector2 from = points[0];
            for (int i = 1, last = points.Count - 1; i <= last; i++) {
                Vector2 end = points[i];
                float length = Vector2.Distance(from, end);
                if (along <= length || i == last) {
                    Vector2 direction = (end - from).normalized;
                    return (from + direction * Mathf.Min(along, length), direction);
                }

                along -= length;
                from = end;
            }

            return (points[0], Vector2.right);
        }

        public static (float distance, float along) GetNearest(List<Vector2> points, Vector2 to) {
            // Координаты по отдельности: город спрашивает об этом миллионы раз
            float best = float.MaxValue, bestAlong = 0f, along = 0f;
            Vector2 from = points[0];
            for (int i = 1, count = points.Count; i < count; i++) {
                Vector2 end = points[i];
                float x = end.x - from.x, y = end.y - from.y, square = x * x + y * y, length = (float)System.Math.Sqrt(square);
                float part = ((to.x - from.x) * x + (to.y - from.y) * y) / (square > 0.01f ? square : 0.01f);
                part = part < 0f ? 0f : part > 1f ? 1f : part;
                float right = from.x + x * part - to.x, up = from.y + y * part - to.y, distance = right * right + up * up;
                if (distance < best) {
                    best = distance;
                    bestAlong = along + length * part;
                }

                along += length;
                from = end;
            }

            return (best < float.MaxValue ? (float)System.Math.Sqrt(best) : best, bestAlong);
        }

        public static bool IsNear(List<Vector2> points, Vector2 to, float reach) {
            const float spare = 0.1f;
            float far = reach + spare;
            Vector2 from = points[0];
            for (int i = 1, count = points.Count; i < count; i++) {
                Vector2 end = points[i];
                bool isAside = from.x > to.x + far && end.x > to.x + far || from.x < to.x - far && end.x < to.x - far || from.y > to.y + far && end.y > to.y + far || from.y < to.y - far && end.y < to.y - far;
                if (!isAside) {
                    return GetNearest(points, to).distance < reach;
                }

                from = end;
            }

            return false;
        }

        public static List<Vector2> Cut(List<Vector2> points, float from, float to) {
            List<Vector2> result = new() { GetPoint(points, from).point };
            float along = 0f;
            for (int i = 1; i < points.Count; i++) {
                along += Vector2.Distance(points[i - 1], points[i]);
                if (along > from && along < to) {
                    result.Add(points[i]);
                }
            }

            result.Add(GetPoint(points, to).point);
            return result;
        }

        public static List<Vector2> Shift(List<Vector2> points, float aside) {
            List<Vector2> result = new();
            for (int i = 0; i < points.Count; i++) {
                Vector2 direction = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                result.Add(points[i] + Vector2.Perpendicular(direction) * aside);
            }

            return result;
        }

        public static List<Vector2> Bend(Vector2 from, Vector2 through, Vector2 to) {
            const int steps = 16;
            List<Vector2> result = new();
            for (int i = 0; i <= steps; i++) {
                float t = i / (float)steps;
                result.Add(Vector2.Lerp(Vector2.Lerp(from, through, t), Vector2.Lerp(through, to, t), t));
            }

            return result;
        }

        public static bool IsInside(List<Vector2> polygon, Vector2 point) {
            bool isInside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++) {
                if (polygon[i].y > point.y != polygon[j].y > point.y && point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x) {
                    isInside = !isInside;
                }
            }

            return isInside;
        }

        public static (Vector2 min, Vector2 max) GetBounds(List<Vector2> points) {
            Vector2 min = points[0], max = points[0];
            foreach (Vector2 point in points) {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            return (min, max);
        }
    }
}
