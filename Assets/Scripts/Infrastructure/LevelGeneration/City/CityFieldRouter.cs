using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Трасса через поле, где улиц нет: ЛЭП, труба от станции до первой улицы. Прямые куски с редкими поворотами
    public class CityFieldRouter {
        private const int CellSize = 20;
        private const float Blocked = float.PositiveInfinity;

        // Если обе клетки дальше от угла дома, чем это, прямая между их серединами его не заденет
        private const float MinClearance = 15f;

        private readonly int _width, _height;
        private readonly float[] _costs;
        private readonly Dictionary<Vector2Int, List<RectInt>> _near = new();
        private readonly float _clearance;

        // Цена — за метр в этом месте. К постройкам трасса не подходит ближе clearance
        public CityFieldRouter(CityPlan plan, float clearance, IEnumerable<RectInt> obstacles, Func<Vector2, float> getCost) {
            _width = plan.Area.width / CellSize;
            _height = plan.Area.height / CellSize;
            _costs = new float[_width * _height];
            _clearance = clearance;
            for (int i = 0; i < _costs.Length; i++) {
                _costs[i] = getCost(GetCenter(i));
            }

            float reach = Mathf.Max(clearance, MinClearance);
            foreach (RectInt building in obstacles) {
                Vector2Int min = GetCell(building.min - Vector2.one * reach), max = GetCell(building.max + Vector2.one * reach);
                foreach (Vector2Int cell in new RectInt(min, max - min + Vector2Int.one).GetCells()) {
                    if (!_near.TryGetValue(cell, out List<RectInt> list)) {
                        _near[cell] = list = new List<RectInt>();
                    }

                    list.Add(building);
                    int index = cell.y * _width + cell.x;
                    if (GetDistance(building, GetCenter(index)) < reach) {
                        _costs[index] = Blocked;
                    }
                }
            }
        }

        // От точки до самой дешёвой из целей. null — дороги нет
        public List<Vector2> Find(Vector2 from, IReadOnlyList<(Vector2 point, float penalty)> targets) {
            Dictionary<int, int> targetByCell = new();
            for (int i = 0; i < targets.Count; i++) {
                int cell = GetIndex(targets[i].point);
                if (!targetByCell.TryGetValue(cell, out int other) || targets[other].penalty > targets[i].penalty) {
                    targetByCell[cell] = i;
                }
            }

            float[] costs = new float[_costs.Length];
            int[] parents = new int[_costs.Length];
            Array.Fill(costs, float.MaxValue);
            CityHeap heap = new();
            int start = GetIndex(from);
            costs[start] = 0f;
            parents[start] = -1;
            heap.Push(0f, start);
            int best = -1;
            float bestCost = float.MaxValue;
            while (heap.Count > 0) {
                (float cost, int cell) = heap.Pop();
                if (cost >= bestCost) {
                    break;
                }

                if (cost > costs[cell]) {
                    continue;
                }

                if (targetByCell.TryGetValue(cell, out int target) && cost + targets[target].penalty < bestCost) {
                    bestCost = cost + targets[target].penalty;
                    best = cell;
                }

                int x = cell % _width, y = cell / _width;
                for (int right = -1; right <= 1; right++) {
                    for (int up = -1; up <= 1; up++) {
                        if (right == 0 && up == 0 || x + right < 0 || y + up < 0 || x + right >= _width || y + up >= _height) {
                            continue;
                        }

                        int next = cell + up * _width + right;
                        // У самой станции или у цели тесно: оттуда выбираемся по чему угодно
                        float price = float.IsPositiveInfinity(_costs[next]) ? Blocked : (GetCost(cell) + _costs[next]) / 2f;
                        float nextCost = cost + price * CellSize * (right != 0 && up != 0 ? 1.414f : 1f);
                        if (nextCost < costs[next]) {
                            costs[next] = nextCost;
                            parents[next] = cell;
                            heap.Push(nextCost, next);
                        }
                    }
                }
            }

            if (best < 0) {
                return null;
            }

            List<Vector2> path = new() { targets[targetByCell[best]].point };
            for (int cell = parents[best]; cell >= 0 && parents[cell] >= 0; cell = parents[cell]) {
                path.Add(GetCenter(cell));
            }

            path.Add(from);
            path.Reverse();
            return Straighten(path);
        }

        // Вместо ступенек сетки — самые длинные прямые, которые почти не дороже
        private List<Vector2> Straighten(List<Vector2> path) {
            const float extra = 1.05f, spare = 5f;
            const int patience = 12;
            List<Vector2> result = new() { path[0] };
            float[] costs = new float[path.Count];
            for (int i = 1; i < path.Count; i++) {
                costs[i] = costs[i - 1] + GetLineCost(path[i - 1], path[i], false);
            }

            for (int from = 0; from < path.Count - 1;) {
                int best = from + 1;
                for (int to = from + 2; to < path.Count && to - best <= patience; to++) {
                    if (GetLineCost(path[from], path[to], true) <= (costs[to] - costs[from]) * extra + spare) {
                        best = to;
                    }
                }

                result.Add(path[best]);
                from = best;
            }

            return result;
        }

        private float GetLineCost(Vector2 from, Vector2 to, bool isStrict) {
            const float step = 5f;
            float length = Vector2.Distance(from, to), cost = 0f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / step));
            for (int i = 0; i <= steps; i++) {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                if (isStrict && !IsClear(point)) {
                    return Blocked;
                }

                cost += GetCost(GetIndex(point)) * length / (steps + 1);
            }

            return cost;
        }

        private bool IsClear(Vector2 point) => !_near.TryGetValue(GetCell(point), out List<RectInt> near) || near.All(b => GetDistance(b, point) >= _clearance);

        private float GetCost(int cell) => float.IsPositiveInfinity(_costs[cell]) ? 1f : _costs[cell];

        private static float GetDistance(RectInt area, Vector2 point) => Vector2.Distance(point, Vector2.Max(area.min, Vector2.Min(area.max, point)));

        private Vector2 GetCenter(int index) => new Vector2(index % _width + 0.5f, index / _width + 0.5f) * CellSize;

        private Vector2Int GetCell(Vector2 point) => new(Mathf.Clamp((int)point.x / CellSize, 0, _width - 1), Mathf.Clamp((int)point.y / CellSize, 0, _height - 1));

        private int GetIndex(Vector2 point) {
            Vector2Int cell = GetCell(point);
            return cell.y * _width + cell.x;
        }
    }
}
