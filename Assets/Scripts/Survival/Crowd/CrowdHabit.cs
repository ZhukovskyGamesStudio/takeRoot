using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Идёт со всеми: общая дорога, а своё место в толпе чуть сбоку и позади
    public class CrowdHabit : IHabit {
        private const float Close = 0.4f;

        private readonly GiantMap _map;
        private readonly List<Vector2Int> _road;
        private readonly Vector2 _side;
        private float _delay;
        private int _next;

        public bool IsDone => _next >= _road.Count;

        public CrowdHabit(GiantMap map, List<Vector2Int> road, Vector2 side, float delay) {
            _map = map;
            _road = road;
            _side = side;
            _delay = delay;
        }

        public void Walk(GiantWalker walker, float speed) {
            if (_delay > 0f) {
                _delay -= Time.deltaTime;
                return;
            }

            // Обратно на общую дорогу идёт в обход стен
            if (walker.IsMoving) {
                walker.Tick(speed);
                return;
            }

            if (IsDone) {
                return;
            }

            // Своё место сбоку может оказаться за углом или за забором: тогда идёт прямо по дороге, а не выходит — в обход
            Vector2 point = GetPlace(_next);
            if (!_map.IsStraightFree(walker.Position, point)) {
                point = _road[_next];
                if (!_map.IsStraightFree(walker.Position, point) && walker.GoTo(_road[_next])) {
                    return;
                }
            }

            walker.Step(point, speed * Time.deltaTime);
            while (_next < _road.Count && IsNear(walker.Position, _next)) {
                _next++;
            }
        }

        private bool IsNear(Vector2 position, int index) => Vector2.Distance(position, GetPlace(index)) < Close || Vector2.Distance(position, _road[index]) < Close;

        private Vector2 GetPlace(int index) {
            Vector2 aside = _road[index] + _side;
            return _map.IsFree(Vector2Int.RoundToInt(aside)) && !_map.IsTight(Vector2Int.RoundToInt(aside)) ? aside : _road[index];
        }

        public void Return(GiantWalker walker) {
            int nearest = _next;
            for (int i = _next; i < _road.Count; i++) {
                if (Vector2.Distance(_road[i], walker.Position) < Vector2.Distance(_road[nearest], walker.Position)) {
                    nearest = i;
                }
            }

            _next = nearest;
            if (!IsDone) {
                walker.GoTo(_road[_next]);
            }
        }
    }
}
