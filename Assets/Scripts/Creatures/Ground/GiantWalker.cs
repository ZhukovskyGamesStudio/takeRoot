using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Ходьба великана: идёт плавно, а не по клеткам
    public class GiantWalker {
        private const float Close = 0.05f;

        private readonly GiantMap _map;
        private readonly Transform _transform;
        private List<Vector2> _path;
        private int _next, _version;
        private Vector2Int _target;
        private bool _isAnyHouse, _isFlying;

        // Куда заходить можно всегда: логово
        public PlacedHouse Home { get; set; }

        // Куда не ступает, даже если пролез бы
        public HashSet<Vector2Int> Avoided { get; set; }
        public bool IsMoving => _path != null;
        public bool IsLookingRight { get; private set; } = true;
        public Vector2 Position => _transform.position;
        public Vector2Int Cell => Vector2Int.RoundToInt(_transform.position);

        public GiantWalker(GiantMap map, Transform transform) {
            _map = map;
            _transform = transform;
        }

        // Возвращает, есть ли туда дорога
        public bool GoTo(Vector2Int target, bool isAnyHouse = false, int limit = int.MaxValue) {
            if (_path != null && _target == target && _version == _map.Version && !_isFlying) {
                return true;
            }

            _target = target;
            _isAnyHouse = isAnyHouse;
            _version = _map.Version;
            _isFlying = false;
            _path = _map.FindPath(FindFreeCell(), target, Home, isAnyHouse, limit, Avoided)?.ConvertAll(c => (Vector2)c);
            _next = _path is { Count: > 1 } ? 1 : 0;
            return _path != null;
        }

        // По готовой дороге. Встанет что-то на пути — дойдёт до её конца в обход
        public void Follow(List<Vector2> road) {
            _target = Vector2Int.RoundToInt(road[^1]);
            _isAnyHouse = false;
            _isFlying = false;
            _version = _map.Version;
            _path = road;
            _next = 0;
        }

        // Напрямик поверх всего
        public void Fly(Vector2Int target) {
            _target = target;
            _isFlying = true;
            _path = new List<Vector2> { target };
            _next = 0;
        }

        public float DistanceLeft => _path == null ? 0f : Vector2.Distance(Position, _target);

        public bool CanStand(Vector2Int cell) => _map.IsFree(cell) && Avoided?.Contains(cell) != true;

        public void Stop() {
            _path = null;
        }

        public void LookAt(Vector2 point) {
            if (Mathf.Abs(point.x - Position.x) > Close) {
                IsLookingRight = point.x > Position.x;
            }
        }

        public void Tick(float speed) {
            float distance = speed * Time.deltaTime;
            if (_path != null && !_isFlying && _version != _map.Version && _next < _path.Count && !_map.IsFree(Vector2Int.RoundToInt(_path[_next]))) {
                Vector2Int target = _target;
                _path = null;
                GoTo(target, _isAnyHouse);
            }

            while (_path != null && distance > 0f) {
                if (_next >= _path.Count) {
                    _path = null;
                    return;
                }

                distance -= Step(_path[_next], distance);
                if (Vector2.Distance(Position, _path[_next]) < Close) {
                    _next++;
                }
            }
        }

        // Возвращает, сколько прошёл
        public float Step(Vector2 point, float distance) {
            Vector2 from = Position, to = Vector2.MoveTowards(from, point, distance);
            LookAt(point);
            _transform.position = new Vector3(to.x, to.y, _transform.position.z);
            return Mathf.Max(Vector2.Distance(from, to), 0.0001f);
        }

        // Стоит вплотную к чему-то: тело задевает занятую клетку
        private Vector2Int FindFreeCell() {
            Vector2Int cell = Cell;
            if (_map.IsFree(cell)) {
                return cell;
            }

            for (int radius = 1; radius <= 3; radius++) {
                for (int x = -radius; x <= radius; x++) {
                    for (int y = -radius; y <= radius; y++) {
                        if (_map.IsFree(cell + new Vector2Int(x, y))) {
                            return cell + new Vector2Int(x, y);
                        }
                    }
                }
            }

            return cell;
        }
    }
}
