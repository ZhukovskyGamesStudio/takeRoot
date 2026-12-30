using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Бродит между привычными местами: остановка, магазин, подъезд, детская площадка
    public class LonerHabit : IHabit {
        private static readonly Vector2 RestSeconds = new(8f, 25f);

        private readonly IReadOnlyList<Vector2Int> _places;
        private float _restUntil;

        public bool IsDone => false;

        public LonerHabit(IReadOnlyList<Vector2Int> places) {
            _places = places;
        }

        public void Walk(GiantWalker walker, float speed) {
            if (walker.IsMoving) {
                walker.Tick(speed * 0.8f);
                if (!walker.IsMoving) {
                    _restUntil = Time.time + Random.Range(RestSeconds.x, RestSeconds.y);
                }
            } else if (Time.time >= _restUntil && !walker.GoTo(_places[Random.Range(0, _places.Count)])) {
                _restUntil = Time.time + RestSeconds.x;
            }
        }

        public void Return(GiantWalker walker) { }
    }
}
