using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Своя дорога в толпе: общая, но чуть сбоку и позади
    public class CrowdRoad {
        private readonly List<Vector2> _points = new();

        // Насколько позже первого выходит
        public float Delay { get; }
        public float StartTime { get; }
        public float Speed { get; }
        public Vector2 End => _points[^1];

        public CrowdRoad(GiantMap map, IReadOnlyList<Vector2Int> road, Vector2 side, float delay, float speed) {
            Delay = delay;
            StartTime = Time.time + delay;
            Speed = speed;
            Vector2 last = road[0];
            foreach (Vector2Int point in road) {
                // Место сбоку может оказаться за углом или за забором: тогда идёт прямо по дороге
                Vector2 aside = point + side;
                Vector2Int cell = Vector2Int.RoundToInt(aside);
                last = map.IsFree(cell) && !map.IsTight(cell) && map.IsStraightFree(last, aside) ? aside : point;
                _points.Add(last);
            }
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
