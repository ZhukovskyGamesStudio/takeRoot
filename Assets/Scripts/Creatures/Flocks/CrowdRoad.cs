using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Своя дорога в толпе: общая, но чуть сбоку и позади
    public class CrowdRoad {
        // По стольким точкам в обе стороны видно, куда дорога идёт
        private const int Ahead = 4;

        private readonly List<Vector2> _points = new();

        // Насколько позже первого выходит
        public float Delay { get; }
        public float StartTime { get; }
        public float Speed { get; }
        public Vector2 End => _points[^1];

        public CrowdRoad(GiantMap map, IReadOnlyList<Vector2Int> road, float lane, float delay, float speed) {
            Delay = delay;
            StartTime = Time.time + delay;
            Speed = speed;
            Vector2 last = road[0];
            for (int i = 0; i < road.Count; i++) {
                Vector2 along = ((Vector2)(road[Mathf.Min(i + Ahead, road.Count - 1)] - road[Mathf.Max(i - Ahead, 0)])).normalized;
                Vector2 side = new Vector2(-along.y, along.x) * lane;
                // Место сбоку может оказаться за углом или за забором: тогда ближе к дороге или прямо по ней
                last = CanWalk(map, last, road[i] + side) ? road[i] + side : CanWalk(map, last, road[i] + side / 2f) ? road[i] + side / 2f : road[i];
                _points.Add(last);
            }
        }

        private static bool CanWalk(GiantMap map, Vector2 from, Vector2 to) {
            Vector2Int cell = Vector2Int.RoundToInt(to);
            return map.IsFree(cell) && !map.IsTight(cell) && map.IsStraightFree(from, to);
        }

        // Отвлёкся — догоняет с ближайшего места
        public List<Vector2> GetRest(Vector2 from) {
            int nearest = 0;
            for (int i = 1; i < _points.Count; i++) {
                if (Vector2.Distance(_points[i], from) < Vector2.Distance(_points[nearest], from)) {
                    nearest = i;
                }
            }

            return _points.GetRange(nearest, _points.Count - nearest);
        }
    }
}
