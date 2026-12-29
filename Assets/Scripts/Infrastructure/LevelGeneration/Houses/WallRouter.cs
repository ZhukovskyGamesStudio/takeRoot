using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Прокладывает провода и трубы внутри стен: от каждой точки кратчайшим путём до того, что уже проложено
    public class WallRouter {
        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private readonly HousePlan _plan;
        private readonly Dictionary<Vector2Int, WireSides> _lines;
        private readonly Func<Vector2Int, float> _getCost;

        // Всё, что уже соединено с источником
        private readonly HashSet<Vector2Int> _connected = new();

        // getCost — цена клетки: через дорогие путь идёт, только если обход ещё длиннее
        public WallRouter(HousePlan plan, Dictionary<Vector2Int, WireSides> lines, Vector2Int source, Func<Vector2Int, float> getCost) {
            _plan = plan;
            _lines = lines;
            _getCost = getCost;
            _lines[source] = WireSides.None;
            _connected.Add(source);
        }

        public void Lay(Vector2Int end) {
            Dictionary<Vector2Int, float> costs = new() { [end] = 0f };
            Dictionary<Vector2Int, Vector2Int> next = new();
            HashSet<Vector2Int> done = new();
            while (true) {
                Vector2Int? closest = null;
                foreach ((Vector2Int cell, float cost) in costs) {
                    if (!done.Contains(cell) && (closest == null || cost < costs[closest.Value])) {
                        closest = cell;
                    }
                }

                if (closest is not { } current) {
                    return;
                }

                if (_connected.Contains(current)) {
                    while (next.TryGetValue(current, out Vector2Int previous)) {
                        _lines.Connect(current, previous);
                        _connected.Add(previous);
                        current = previous;
                    }

                    return;
                }

                done.Add(current);
                foreach (Vector2Int step in Steps) {
                    Vector2Int neighbour = current + step;
                    if (done.Contains(neighbour) || !_plan.Walls.Contains(neighbour) && !_plan.IsPassage(neighbour)) {
                        continue;
                    }

                    float cost = costs[current] + _getCost(neighbour);
                    if (cost < costs.GetValueOrDefault(neighbour, float.MaxValue)) {
                        costs[neighbour] = cost;
                        next[neighbour] = current;
                    }
                }
            }
        }
    }
}
