using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Земля глазами великана: где он пролезет и что видит. Верхних этажей и подвалов для него нет
    public class GiantMap {
        private enum Ground : byte {
            Blocked,
            Outdoors,
            Indoors
        }

        private static readonly Vector2Int[] Steps = {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right, new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
        };

        // Первые шаги прямые, дальше наискосок
        private const int Sides = 4;
        private static readonly int[] StepsX = System.Array.ConvertAll(Steps, s => s.x), StepsY = System.Array.ConvertAll(Steps, s => s.y);

        // У стены тесно: посередине прохода идти приятнее
        private const float TightCost = 1.5f, HazardCost = 12f, EdgeCost = 4f, Diagonal = 1.41f;

        // Длиннее самого крупного зверя: тело не свешивается за карту
        private const int EdgeWidth = 5;

        private readonly IGridService _grid;
        private readonly IRoomService _rooms;
        private readonly RectInt _area;
        private readonly Ground[] _ground;
        private readonly bool[] _isTight, _isHazard, _isReachable, _isEdge;
        private readonly HashSet<Vector2Int> _viewBlockers = new();

        private readonly float[] _cost, _estimate;
        private readonly int[] _from, _stamp;
        private readonly CellHeap _open;
        private int _search;
        private bool _isOutdated = true;

        // Растёт, когда на карте что-то построили или сломали
        public int Version { get; private set; }

        public GiantMap(IGridService grid, IRoomService rooms, RectInt area) {
            _grid = grid;
            _rooms = rooms;
            _area = area;
            int count = area.width * area.height;
            _ground = new Ground[count];
            _isTight = new bool[count];
            _isHazard = new bool[count];
            _isReachable = new bool[count];
            _isEdge = new bool[count];
            RectInt inner = new(area.xMin + EdgeWidth, area.yMin + EdgeWidth, area.width - EdgeWidth * 2, area.height - EdgeWidth * 2);
            for (int i = 0; i < count; i++) {
                _isEdge[i] = !inner.Contains(GetCell(i));
            }

            _cost = new float[count];
            _estimate = new float[count];
            _from = new int[count];
            _stamp = new int[count];
            _open = new CellHeap(count);
            _grid.OnObstaclesChanged += () => {
                _isOutdated = true;
                Version++;
            };
        }

        public RectInt Area => _area;

        public bool IsFree(Vector2Int cell) {
            Refresh();
            return _area.Contains(cell) && _ground[GetIndex(cell)] != Ground.Blocked;
        }

        public bool IsOutdoors(Vector2Int cell) {
            Refresh();
            return _area.Contains(cell) && _ground[GetIndex(cell)] == Ground.Outdoors;
        }

        // Дотянется ли сюда великан с улицы через открытые проёмы
        public bool IsReachable(Vector2Int cell) {
            Refresh();
            return _area.Contains(cell) && _isReachable[GetIndex(cell)];
        }

        // Полоса у края карты: через неё приходят и уходят, но не живут
        public bool IsEdge(Vector2Int cell) => !_area.Contains(cell) || _isEdge[GetIndex(cell)];

        public bool IsTight(Vector2Int cell) => !IsFree(cell) || _isTight[GetIndex(cell)];

        // Пройдёт ли напрямик, ни на что не наступив
        public bool IsStraightFree(Vector2 from, Vector2 to) {
            const float step = 0.1f;
            int count = Mathf.CeilToInt(Vector2.Distance(from, to) / step);
            for (int i = 0; i <= count; i++) {
                if (!IsFree(Vector2Int.RoundToInt(count == 0 ? to : Vector2.Lerp(from, to, (float)i / count)))) {
                    return false;
                }
            }

            return true;
        }

        public bool CanSee(Vector2Int from, Vector2Int to) {
            Refresh();
            return LineOfViewAlgorithm.CanSee(from, to, _viewBlockers);
        }

        // Аномалий сторонятся и звери
        public void SetHazard(IEnumerable<Vector2Int> cells) {
            foreach (Vector2Int cell in cells) {
                if (_area.Contains(cell)) {
                    _isHazard[GetIndex(cell)] = true;
                }
            }
        }

        // house — единственный дом, куда можно заходить. isAnyHouse — можно в любой открытый проём.
        // avoided — куда не ступать: кто там уже стоит, может только выйти
        public List<Vector2Int> FindPath(Vector2Int start, Vector2Int end, PlacedHouse house, bool isAnyHouse, int limit = int.MaxValue, HashSet<Vector2Int> avoided = null) {
            Refresh();
            if (!_area.Contains(start) || !_area.Contains(end)) {
                return null;
            }

            // Забежал в чужой дом за добычей — должен суметь и выйти
            PlacedHouse current = _ground[GetIndex(start)] == Ground.Indoors ? _rooms.Get(start).House : null;
            if (!CanEnter(GetIndex(end), end.x, end.y, house, current, isAnyHouse) || avoided != null && avoided.Contains(end)) {
                return null;
            }

            _search++;
            _open.Clear();
            int startIndex = GetIndex(start), endIndex = GetIndex(end);
            Visit(startIndex, startIndex, 0f, Vector2Int.Distance(start, end));
            int minX = _area.xMin, maxX = _area.xMax, minY = _area.yMin, maxY = _area.yMax, width = _area.width;
            for (int visited = 0; _open.Count > 0 && visited < limit; visited++) {
                int index = _open.Pop(out float estimate);
                if (index == endIndex) {
                    return CollectPath(startIndex, endIndex);
                }

                // Сюда уже нашлась дорога короче, её и обошли
                if (estimate > _estimate[index]) {
                    continue;
                }

                Vector2Int cell = GetCell(index);
                float passed = _cost[index];
                bool isLeaving = avoided == null || avoided.Contains(cell);
                for (int i = 0; i < Steps.Length; i++) {
                    int stepX = StepsX[i], stepY = StepsY[i], x = cell.x + stepX, y = cell.y + stepY;
                    if (x < minX || x >= maxX || y < minY || y >= maxY) {
                        continue;
                    }

                    // Сначала цена: чаще всего клетка уже обойдена, и остальное проверять незачем
                    bool isDiagonal = i >= Sides;
                    int nextIndex = index + stepY * width + stepX;
                    float cost = passed + (isDiagonal ? Diagonal : 1f) + (_isTight[nextIndex] ? TightCost : 0f) + (_isHazard[nextIndex] ? HazardCost : 0f) + (_isEdge[nextIndex] ? EdgeCost : 0f);
                    if (_stamp[nextIndex] == _search && cost >= _cost[nextIndex] || !CanEnter(nextIndex, x, y, house, current, isAnyHouse) || !isLeaving && avoided.Contains(new Vector2Int(x, y))) {
                        continue;
                    }

                    if (isDiagonal && (!CanEnter(index + stepX, x, cell.y, house, current, isAnyHouse) || !CanEnter(index + stepY * width, cell.x, y, house, current, isAnyHouse))) {
                        continue;
                    }

                    float leftX = x - end.x, leftY = y - end.y;
                    Visit(nextIndex, index, cost, (float)System.Math.Sqrt(leftX * leftX + leftY * leftY));
                }
            }

            return null;
        }

        private void Visit(int index, int from, float cost, float left) {
            _stamp[index] = _search;
            _from[index] = from;
            _cost[index] = cost;
            _estimate[index] = cost + left;
            _open.Push(index, _estimate[index]);
        }

        private List<Vector2Int> CollectPath(int start, int end) {
            List<Vector2Int> path = new();
            for (int index = end; index != start; index = _from[index]) {
                path.Add(GetCell(index));
            }

            path.Add(GetCell(start));
            path.Reverse();
            return path;
        }

        private bool CanEnter(int index, int x, int y, PlacedHouse house, PlacedHouse current, bool isAnyHouse) {
            Ground ground = _ground[index];
            return ground == Ground.Outdoors || ground == Ground.Indoors && (isAnyHouse || IsIn(house, x, y) || IsIn(current, x, y));
        }

        private static bool IsIn(PlacedHouse house, int x, int y) => house != null && house.Area.Contains(new Vector2Int(x, y));

        private void Refresh() {
            if (!_isOutdated) {
                return;
            }

            _isOutdated = false;
            for (int i = 0; i < _ground.Length; i++) {
                Vector2Int cell = GetCell(i);
                _ground[i] = _grid.IsOccupiedPos(cell.x, cell.y) ? Ground.Blocked : _rooms.Get(cell).IsOutdoors ? Ground.Outdoors : Ground.Indoors;
            }

            for (int i = 0; i < _ground.Length; i++) {
                _isTight[i] = HasBlockedNeighbour(GetCell(i));
            }

            FindViewBlockers();
            FindReachable();
        }

        private bool HasBlockedNeighbour(Vector2Int cell) {
            foreach (Vector2Int step in Steps) {
                if (!_area.Contains(cell + step) || _ground[GetIndex(cell + step)] == Ground.Blocked) {
                    return true;
                }
            }

            return false;
        }

        private void FindViewBlockers() {
            _viewBlockers.Clear();
            _viewBlockers.UnionWith(_grid.Walls);
            foreach (GridObject obstacle in _grid.Obstacles) {
                if (obstacle == null || !obstacle.BlocksView) {
                    continue;
                }

                for (int x = 0; x < obstacle.SizeX; x++) {
                    _viewBlockers.Add(new Vector2Int(obstacle.X + x, obstacle.Y));
                }
            }
        }

        // Заливка со всех уличных клеток сразу
        private void FindReachable() {
            System.Array.Clear(_isReachable, 0, _isReachable.Length);
            Queue<int> queue = new();
            for (int i = 0; i < _ground.Length; i++) {
                if (_ground[i] == Ground.Outdoors) {
                    _isReachable[i] = true;
                    queue.Enqueue(i);
                }
            }

            while (queue.Count > 0) {
                Vector2Int cell = GetCell(queue.Dequeue());
                for (int side = 0; side < 4; side++) {
                    Vector2Int next = cell + Steps[side];
                    if (!_area.Contains(next) || _ground[GetIndex(next)] == Ground.Blocked || _isReachable[GetIndex(next)]) {
                        continue;
                    }

                    _isReachable[GetIndex(next)] = true;
                    queue.Enqueue(GetIndex(next));
                }
            }
        }

        private int GetIndex(Vector2Int cell) => (cell.y - _area.y) * _area.width + cell.x - _area.x;
        private Vector2Int GetCell(int index) => new(_area.x + index % _area.width, _area.y + index / _area.width);
    }
}
