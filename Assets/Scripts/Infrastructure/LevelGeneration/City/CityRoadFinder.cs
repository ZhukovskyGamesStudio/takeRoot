using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Ищет, куда выйдет новый проезд, и прокладывает его
    public class CityRoadFinder {
        public const float DriveWidth = 6f, ToFacade = 6f;
        private const GroundFlags Solid = GroundFlags.Building | GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Reserved;

        // Дороги рядом с кварталом и все дороги города
        public readonly CityRoadMap Near, All;
        private readonly CityPlan _plan;
        private readonly List<List<Vector2>> _near = new();

        public CityRoadFinder(CityPlan plan, CityRoadMap near) {
            _plan = plan;
            Near = near;
            All = new CityRoadMap(plan);
        }

        public void AddDrive(List<Vector2> points) {
            _plan.Drives.Add(new CityDrive { Points = points });
            Near.Add(points);
            All.Add(points);
            _plan.Ground.DrawLine(points, DriveWidth, GroundFlags.Street);
        }

        public Vector2? FindRoad(Vector2 from, Vector2 step, List<Vector2> own, float maxLength, HashSet<List<Vector2>> targets = null, float toFacade = ToFacade) {
            const float near = 0.8f, alongside = 9f, minLength = 6f, parallel = 0.8f, maxJog = 4f, jogLength = 6f;
            for (float i = 1f; i <= maxLength; i++) {
                Vector2 point = from + step * i;
                // Свой же проезд рядом: вышла бы петля вокруг пустого места
                if (!IsPassable(point - step, point, toFacade) || i > minLength && CityCurve.IsNear(own, point, 1f)) {
                    return null;
                }

                Near.Find(point, alongside, own, _near);
                foreach (List<Vector2> road in _near) {
                    (float distance, float along) = CityCurve.GetNearest(road, point);
                    bool isAlong = Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(road, along).direction, step)) > parallel;
                    Vector2 nearest = CityCurve.GetPoint(road, along).point;
                    float aside = Mathf.Abs(Vector2.Dot(nearest - point, Vector2.Perpendicular(step)));
                    if (isAlong && aside < maxJog && Vector2.Dot(nearest - point, step) > 0f) {
                        // Чужой проезд начинается впереди и идёт туда же: до его конца доходят чуть наискосок
                        if (distance < jogLength && targets?.Contains(road) != false && IsPassable(point, nearest)) {
                            return nearest;
                        }

                        continue;
                    }

                    if (distance < near) {
                        return isAlong || targets?.Contains(road) == false ? null : point;
                    }

                    // Бок о бок с другой дорогой не строят
                    if (isAlong && i > minLength) {
                        return null;
                    }
                }
            }

            return null;
        }

        public bool IsPassable(Vector2 from, Vector2 to, float toFacade = ToFacade) {
            Vector2 aside = Vector2.Perpendicular((to - from).normalized) * toFacade;
            int steps = Mathf.CeilToInt((to - from).magnitude);
            for (int i = 0; i <= steps; i++) {
                Vector2 point = Vector2.Lerp(from, to, i / (float)Mathf.Max(1, steps));
                if (_plan.Ground.Has(point, Solid) || _plan.Ground.Has(point + aside, Solid) || _plan.Ground.Has(point - aside, Solid)) {
                    return false;
                }
            }

            return true;
        }
    }
}
