using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Прокладывает провода и трубы внутри стен: от каждой точки кратчайшим путём до того, что уже проложено
    public class WallRouter {
        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private readonly Func<Vector2Int, bool> _isOpen;
        private readonly Dictionary<Vector2Int, WireSides> _lines;
        private readonly Func<Vector2Int, float> _getCost;

        // Всё, что уже соединено с источником
        private readonly HashSet<Vector2Int> _connected = new();

        // Клетки, до которых дошёл поиск. Из равных по цене первой берут ту, что нашли раньше
        private readonly Dictionary<Vector2Int, Step> _found = new();
        private readonly List<(float cost, int order, Vector2Int cell)> _heap = new();

        // getCost — цена клетки: через дорогие путь идёт, только если обход ещё длиннее
        public WallRouter(HousePlan plan, Dictionary<Vector2Int, WireSides> lines, Vector2Int source, Func<Vector2Int, float> getCost)
            : this(c => plan.Walls.Contains(c) || plan.IsPassage(c), lines, source, getCost) { }

        // isOpen — где можно вести
        public WallRouter(Func<Vector2Int, bool> isOpen, Dictionary<Vector2Int, WireSides> lines, Vector2Int source, Func<Vector2Int, float> getCost) {
            _isOpen = isOpen;
            _lines = lines;
            _getCost = getCost;
            _lines[source] = WireSides.None;
            _connected.Add(source);
        }

        public void Lay(Vector2Int end) {
            _found.Clear();
            _heap.Clear();
            _found[end] = new Step { Order = 0, Next = end };
            Push((0f, 0, end));
            while (_heap.Count > 0) {
                (float cost, _, Vector2Int current) = Pop();
                Step found = _found[current];
                if (found.IsDone) {
                    continue;
                }

                if (_connected.Contains(current)) {
                    Connect(current);
                    return;
                }

                found.IsDone = true;
                _found[current] = found;
                foreach (Vector2Int step in Steps) {
                    Visit(current + step, current, cost);
                }
            }
        }

        private void Visit(Vector2Int cell, Vector2Int from, float costBefore) {
            bool isKnown = _found.TryGetValue(cell, out Step found);
            if (isKnown ? found.IsDone : !_isOpen(cell)) {
                return;
            }

            float cost = costBefore + _getCost(cell);
            if (isKnown && cost >= found.Cost) {
                return;
            }

            found = new Step { Cost = cost, Next = from, Order = isKnown ? found.Order : _found.Count };
            _found[cell] = found;
            Push((cost, found.Order, cell));
        }

        private void Connect(Vector2Int cell) {
            for (Vector2Int next = _found[cell].Next; next != cell; next = _found[cell].Next) {
                _lines.Connect(cell, next);
                _connected.Add(next);
                cell = next;
            }
        }

        private void Push((float cost, int order, Vector2Int cell) item) {
            _heap.Add(item);
            int index = _heap.Count - 1;
            while (index > 0 && IsBefore(item, _heap[(index - 1) / 2])) {
                _heap[index] = _heap[(index - 1) / 2];
                index = (index - 1) / 2;
            }

            _heap[index] = item;
        }

        private (float cost, int order, Vector2Int cell) Pop() {
            (float, int, Vector2Int) top = _heap[0];
            (float, int, Vector2Int) last = _heap[^1];
            _heap.RemoveAt(_heap.Count - 1);
            if (_heap.Count == 0) {
                return top;
            }

            int index = 0;
            while (true) {
                int child = index * 2 + 1;
                if (child >= _heap.Count) {
                    break;
                }

                if (child + 1 < _heap.Count && IsBefore(_heap[child + 1], _heap[child])) {
                    child++;
                }

                if (!IsBefore(_heap[child], last)) {
                    break;
                }

                _heap[index] = _heap[child];
                index = child;
            }

            _heap[index] = last;
            return top;
        }

        private static bool IsBefore((float cost, int order, Vector2Int cell) a, (float cost, int order, Vector2Int cell) b) {
            return a.cost < b.cost || a.cost == b.cost && a.order < b.order;
        }

        private struct Step {
            public float Cost;
            public int Order;

            // Следующая клетка к точке, от которой ищут. У самой точки — она же
            public Vector2Int Next;
            public bool IsDone;
        }
    }
}
