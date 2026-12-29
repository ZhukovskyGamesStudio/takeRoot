using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Общая линия под землёй вдоль улицы: кабель или водопровод. От неё расходятся вводы в дома
    public static class StreetMain {
        public static RoadLine FindStreet(DistrictPlan plan, Vector2 house) {
            return plan.Roads.Where(r => r.IsStreet && !r.IsTrack).OrderBy(r => CityCurve.GetNearest(r.Points, house).distance).FirstOrDefault();
        }

        // distance — от оси улицы в сторону дома
        public static List<Vector2> Lay(RoadLine street, Vector2 house, float distance) {
            (Vector2 near, Vector2 along) = CityCurve.GetPoint(street.Points, CityCurve.GetNearest(street.Points, house).along);
            float side = Mathf.Sign(Vector2.Dot(Vector2.Perpendicular(along), house - near)) * distance;
            List<Vector2> main = new();
            for (int i = 0; i < street.Points.Count; i++) {
                Vector2 direction = street.Points[Mathf.Min(i + 1, street.Points.Count - 1)] - street.Points[Mathf.Max(i - 1, 0)];
                main.Add(street.Points[i] + Vector2.Perpendicular(direction.normalized) * side);
            }

            return main;
        }

        public static Vector2 GetNearest(IReadOnlyList<Vector2> points, Vector2 to) {
            return CityCurve.GetPoint(points, CityCurve.GetNearest(points, to).along).point;
        }
    }
}
