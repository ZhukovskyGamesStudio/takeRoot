using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Ведёт траншею от ввода до уже проложенной сети того же вида. Копают прямо, с редкими поворотами на 90° и 45°, поперёк чужих труб, а не вдоль
    public class NetworkRouter {
        private const int Turns = 8, Axes = 4;
        private const float Diagonal = 1.41421f, Unreachable = float.MaxValue;

        // Среди прямых домов наискосок не дешевле, чем углом
        private const float DiagonalAmongHouses = 1.95f;

        // Кабель от будки к столбу и щиту кладут прямыми углами
        private const float DiagonalCable = 2.4f;

        // Горячей воде рядом с отоплением
        private const float InTrench = 0.4f;

        // Ближе к чужому фундаменту не копают вовсе
        private const float ToFoundation = 1.2f;

        // Дороже этого крюк уже не нужен: дальше ищут самым коротким путём
        private const int MaxSteps = 260000;

        private static readonly Vector2Int[] Directions = { new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1), new(0, -1), new(1, -1) };

        // Цена клетки рядом с чужой сетью: вдоль неё, наискосок и поперёк
        private static readonly float[] BesideCosts = GetCosts(4f, 1f, 0.2f), OverCosts = GetCosts(9f, 1.5f, 0.4f), TrenchCosts = GetCosts(-0.35f, 0f, 0f);

        private readonly NetworkGround _ground;
        private readonly float[] _cost, _toTree, _reached;
        private readonly byte[] _beside, _over, _trench;
        private readonly bool[] _nearWell;
        private readonly int[] _from, _stamp, _passed;
        private readonly StateHeap _heap = new();
        private readonly Queue<int> _spreading = new();
        private NetworkKind _kind;
        private int _search;

        // Сколько самое меньшее стоит клетка до цели. Больше — быстрее, но путь уже не лучший
        private float _hope;

        public NetworkRouter(NetworkGround ground) {
            _ground = ground;
            _cost = new float[ground.Count];
            _toTree = new float[ground.Count];
            _beside = new byte[ground.Count];
            _over = new byte[ground.Count];
            _trench = new byte[ground.Count];
            _nearWell = new bool[ground.Count];
            _reached = new float[ground.Count * Turns];
            _from = new int[ground.Count * Turns];
            _stamp = new int[ground.Count * Turns];
            _passed = new int[ground.Count * Turns];
        }

        // Следующая сеть: заново, что по дороге лежит чужого
        public void Begin(NetworkKind kind, IEnumerable<NetworkTree> laid) {
            _kind = kind;
            Array.Clear(_beside, 0, _beside.Length);
            Array.Clear(_over, 0, _over.Length);
            Array.Clear(_trench, 0, _trench.Length);
            Array.Clear(_nearWell, 0, _nearWell.Length);
            Array.Fill(_toTree, Unreachable);
            for (int i = 0; i < _cost.Length; i++) {
                _cost[i] = _ground.GetCost(i, kind);
            }

            foreach (NetworkTree tree in laid) {
                foreach (NetworkLink link in tree.Links) {
                    if (!link.IsOverhead) {
                        Mark(link.Points, tree.Kind);
                    }
                }
            }
        }

        // Чужие сети рядом: насколько тесно здесь начинать
        public float GetCrowding(Vector2Int cell) {
            const float beside = 10f, over = 30f;
            int index = _ground.GetIndex(cell);
            return (_beside[index] != 0 ? beside : 0f) + (_over[index] != 0 ? over : 0f);
        }

        // Рядом с колодцем не врезаются, только в него самого
        public void AddWell(Vector2 place) {
            const int apart = 4;
            Vector2Int center = Vector2Int.RoundToInt(place);
            foreach (Vector2Int cell in new RectInt(center.x - apart, center.y - apart, 2 * apart + 1, 2 * apart + 1).GetCells()) {
                if (_ground.Area.Contains(cell) && cell != center) {
                    _nearWell[_ground.GetIndex(cell)] = true;
                }
            }
        }

        // Чужая или своя сеть, к которой не подключиться
        public void Mark(List<Vector2> points, NetworkKind other) {
            const float over = 0.75f, trench = 2.3f;
            float spacing = NetworkSizes.GetSpacing(_kind, other) - 0.05f, reach = Mathf.Max(spacing, over);
            bool isShared = NetworkSizes.IsSharedTrench(_kind, other);
            for (int i = 1; i < points.Count; i++) {
                byte axis = (byte)(1 << GetAxis(points[i] - points[i - 1]));
                foreach ((Vector2Int cell, float _, float aside) in _ground.GetNear(points[i - 1], points[i], isShared ? trench : reach)) {
                    int index = _ground.GetIndex(cell);
                    if (aside < over) {
                        _over[index] |= axis;
                    } else if (aside < spacing) {
                        _beside[index] |= axis;
                    } else if (isShared) {
                        _trench[index] |= axis;
                    }
                }
            }
        }

        private static int GetAxis(Vector2 way) => Mathf.RoundToInt(Mathf.Atan2(way.y, way.x) / (Mathf.PI / Axes) + Turns) % Axes;

        // Сюда можно прийти: клетки самой сети
        public void AddGoal(List<Vector2> points) {
            const float line = 0.75f;
            for (int i = 1; i < points.Count; i++) {
                foreach ((Vector2Int cell, float _, float _) in _ground.GetNear(points[i - 1], points[i], line)) {
                    SetGoal(_ground.GetIndex(cell));
                }
            }

            Spread();
        }

        public void AddGoal(IEnumerable<Vector2Int> cells) {
            foreach (Vector2Int cell in cells) {
                SetGoal(_ground.GetIndex(cell));
            }

            Spread();
        }

        private void SetGoal(int index) {
            if (_toTree[index] > 0f && _ground.GetDistanceToHouse(index) >= ToFoundation) {
                _toTree[index] = 0f;
                _spreading.Enqueue(index);
            }
        }

        // Сколько от каждой клетки до сети по прямой: после новой ветки обновляются только те, кому она ближе
        private void Spread() {
            int width = _ground.Width, height = _ground.Area.height;
            while (_spreading.Count > 0) {
                int index = _spreading.Dequeue(), x = index % width, y = index / width;
                for (int turn = 0; turn < Turns; turn++) {
                    int nextX = x + Directions[turn].x, nextY = y + Directions[turn].y;
                    if (nextX < 0 || nextY < 0 || nextX >= width || nextY >= height) {
                        continue;
                    }

                    int next = nextY * width + nextX;
                    float distance = _toTree[index] + (turn % 2 == 0 ? 1f : Diagonal);
                    if (distance < _toTree[next] - 0.001f) {
                        _toTree[next] = distance;
                        _spreading.Enqueue(next);
                    }
                }
            }
        }

        public float GetDistanceToGoal(Vector2Int cell) => _ground.Area.Contains(cell) ? _toTree[_ground.GetIndex(cell)] : Unreachable;

        // Путь по клеткам от одного из начал до сети, углы и концы. null — не пройти. plot — свой участок, чужие обходят
        public List<Vector2> Find(IReadOnlyList<(Vector2Int cell, Vector2Int direction)> starts, short plot) {
            const float straight = 3f;
            float cheapest = _kind == NetworkKind.HotWater ? InTrench : 1f;
            return Find(starts, plot, cheapest, false) ?? Find(starts, plot, cheapest * straight, true);
        }

        private List<Vector2> Find(IReadOnlyList<(Vector2Int cell, Vector2Int direction)> starts, short plot, float hope, bool isQuick) {
            _search++;
            _hope = hope;
            _heap.Clear();
            foreach ((Vector2Int cell, Vector2Int direction) in starts) {
                if (!_ground.Area.Contains(cell)) {
                    continue;
                }

                int index = _ground.GetIndex(cell);
                for (int turn = 0; turn < Turns; turn++) {
                    if (direction == default ? turn % 2 == 0 : Directions[turn] == direction) {
                        Reach(index * Turns + turn, 0f, -1);
                    }
                }
            }

            int width = _ground.Width, height = _ground.Area.height;
            for (int step = 0; (isQuick || step < MaxSteps) && _heap.TryPop(out float estimate, out int state); step++) {
                int index = state / Turns, turn = state % Turns;
                float reached = _reached[state];
                // Второй раз туда же не заходят, поэтому быстрый поиск всегда доходит до конца
                if (_passed[state] == _search) {
                    continue;
                }

                if (_toTree[index] == 0f) {
                    return Restore(state);
                }

                if (isQuick) {
                    _passed[state] = _search;
                } else if (estimate > reached + _toTree[index] * hope + 0.01f) {
                    continue;
                }

                int x = index % width, y = index / width;
                for (int change = -2; change <= 2; change++) {
                    int way = (turn + change + Turns) % Turns, nextX = x + Directions[way].x, nextY = y + Directions[way].y;
                    if (nextX < 0 || nextY < 0 || nextX >= width || nextY >= height) {
                        continue;
                    }

                    int next = nextY * width + nextX;
                    if (_ground.GetDistanceToHouse(next) < ToFoundation) {
                        continue;
                    }

                    Reach(next * Turns + way, reached + GetTurnCost(index, turn, change) + GetStepCost(next, way, plot), state);
                }
            }

            return null;
        }

        private void Reach(int state, float cost, int from) {
            if (_stamp[state] == _search && _reached[state] <= cost || _passed[state] == _search) {
                return;
            }

            _stamp[state] = _search;
            _reached[state] = cost;
            _from[state] = from;
            _heap.Push(cost + _toTree[state / Turns] * _hope, state);
        }

        private float GetStepCost(int index, int way, short plot) {
            const float foreignPlot = 3f, underThings = 0.5f, hatchAtMeeting = 14f, besideWell = 8f;
            int axis = way % Axes;
            if (_kind == NetworkKind.HotWater) {
                // Горячая вода выходит из канала отопления только у самых вводов
                return axis % 2 == 0 ? GetHotCost(index, axis) : GetHotCost(index, axis) * Diagonal;
            }

            float cost = _cost[index] + BesideCosts[_beside[index] * Axes + axis] + OverCosts[_over[index] * Axes + axis] + TrenchCosts[_trench[index] * Axes + axis];
            short owner = _ground.GetPlot(index);
            if (owner != 0 && owner != plot) {
                cost += foreignPlot;
            }

            // Вдоль забора или живой изгороди колодцев не поставить
            if (_kind == NetworkKind.Sewer && !_ground.IsHatchPlace(_ground.GetCell(index))) {
                cost += underThings;
            }

            cost *= axis % 2 == 0 ? 1f : _kind == NetworkKind.LowVoltage ? DiagonalCable : _ground.IsSlanted(index) ? Diagonal : DiagonalAmongHouses;
            if (_toTree[index] > 0f) {
                return cost;
            }

            // На ответвлении будет колодец
            bool isBadPlace = HasWells(_kind) && !_ground.IsHatchPlace(_ground.GetCell(index));
            return cost + (isBadPlace ? hatchAtMeeting : 0f) + (_nearWell[index] ? besideWell : 0f);
        }

        private float GetHotCost(int index, int axis) {
            const float alone = 1.5f;
            bool isInTrench = (_trench[index] >> axis & 1) != 0;
            return (isInTrench ? InTrench : _cost[index] + alone) + BesideCosts[_beside[index] * Axes + axis] + OverCosts[_over[index] * Axes + axis];
        }

        private float GetTurnCost(int index, int turn, int change) {
            const float slight = 5f, square = 7f, corner = 16f, withWell = 5f, noPlace = 25f;
            if (change == 0) {
                return 0f;
            }

            float cost = change is 1 or -1 ? slight : turn % 2 == 0 || _ground.IsSlanted(index) ? square : corner;
            // У стоков на каждом повороте колодец
            return _kind != NetworkKind.Sewer ? cost : cost + withWell + (_ground.IsHatchPlace(_ground.GetCell(index)) ? 0f : noPlace);
        }

        private static bool HasWells(NetworkKind kind) => kind is NetworkKind.Sewer or NetworkKind.Heat or NetworkKind.Telecom;

        private List<Vector2> Restore(int state) {
            List<Vector2> points = new();
            for (int at = state; at >= 0; at = _from[at]) {
                points.Add(_ground.GetCell(at / Turns));
            }

            points.Reverse();
            return NetworkTree.RemoveStraight(points);
        }

        // По маске направлений чужих сетей и своему направлению
        private static float[] GetCosts(float along, float slanted, float across) {
            float[] costs = new float[(1 << Axes) * Axes];
            for (int mask = 1; mask < 1 << Axes; mask++) {
                for (int axis = 0; axis < Axes; axis++) {
                    bool Has(int other) => (mask >> ((other + Axes) % Axes) & 1) != 0;
                    costs[mask * Axes + axis] = Has(axis) ? along : Has(axis - 1) || Has(axis + 1) ? slanted : across;
                }
            }

            return costs;
        }

        // Двоичная куча: сначала самое дешёвое
        private class StateHeap {
            private (float cost, int state)[] _items = new (float, int)[1024];
            private int _count;

            public void Clear() => _count = 0;

            public void Push(float cost, int state) {
                if (_count == _items.Length) {
                    Array.Resize(ref _items, _count * 2);
                }

                int at = _count++;
                while (at > 0) {
                    int parent = (at - 1) / 2;
                    if (_items[parent].cost <= cost) {
                        break;
                    }

                    _items[at] = _items[parent];
                    at = parent;
                }

                _items[at] = (cost, state);
            }

            public bool TryPop(out float cost, out int state) {
                if (_count == 0) {
                    (cost, state) = (0f, 0);
                    return false;
                }

                (cost, state) = _items[0];
                (float cost, int state) last = _items[--_count];
                int at = 0;
                while (true) {
                    int child = at * 2 + 1;
                    if (child >= _count) {
                        break;
                    }

                    if (child + 1 < _count && _items[child + 1].cost < _items[child].cost) {
                        child++;
                    }

                    if (_items[child].cost >= last.cost) {
                        break;
                    }

                    _items[at] = _items[child];
                    at = child;
                }

                _items[at] = last;
                return true;
            }
        }
    }
}
