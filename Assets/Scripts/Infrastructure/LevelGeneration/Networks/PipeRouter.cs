using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // То же, что WallRouter, но для сотен квартир девятиэтажки: цены целые, поэтому ближайшая клетка находится сразу, без перебора
    public class PipeRouter {
        private readonly StoreyMap _map;
        private readonly Func<Vector2Int, int> _getCost;

        // По каким клеткам идёт труба и куда из них продолжается
        public readonly Dictionary<Vector2Int, WireSides> Lines = new();

        // getCost — цена клетки, не меньше единицы
        public PipeRouter(StoreyMap map, Vector2Int source, Func<Vector2Int, int> getCost) {
            _map = map;
            _getCost = getCost;
            Lines[source] = WireSides.None;
        }

        // Кратчайшим путём до того, что уже проложено
        public void Lay(Vector2Int end) {
            Dictionary<Vector2Int, int> costs = new() { [end] = 0 };
            Dictionary<Vector2Int, Vector2Int> next = new();
            HashSet<Vector2Int> done = new();
            List<List<Vector2Int>> queue = new() { new List<Vector2Int> { end } };
            for (int cost = 0; cost < queue.Count; cost++) {
                for (int i = 0; i < queue[cost].Count; i++) {
                    Vector2Int current = queue[cost][i];
                    if (Lines.ContainsKey(current)) {
                        Connect(current, next);
                        return;
                    }

                    if (!done.Add(current)) {
                        continue;
                    }

                    foreach (Vector2Int step in StoreyMap.Steps) {
                        Vector2Int neighbour = current + step;
                        if (done.Contains(neighbour) || !_map.IsWall(neighbour) && !_map.IsPassage(neighbour)) {
                            continue;
                        }

                        int total = cost + _getCost(neighbour);
                        if (total < costs.GetValueOrDefault(neighbour, int.MaxValue)) {
                            costs[neighbour] = total;
                            next[neighbour] = current;
                            while (queue.Count <= total) {
                                queue.Add(new List<Vector2Int>());
                            }

                            queue[total].Add(neighbour);
                        }
                    }
                }
            }
        }

        // Сколько стоит труба из end до каждой клетки, но не дальше max
        public Dictionary<Vector2Int, int> GetCosts(Vector2Int end, int max) {
            Dictionary<Vector2Int, int> costs = new() { [end] = 0 };
            List<List<Vector2Int>> queue = new() { new List<Vector2Int> { end } };
            for (int cost = 0; cost < queue.Count; cost++) {
                foreach (Vector2Int current in queue[cost]) {
                    if (costs[current] < cost) {
                        continue;
                    }

                    foreach (Vector2Int step in StoreyMap.Steps) {
                        Vector2Int neighbour = current + step;
                        if (!_map.IsWall(neighbour) && !_map.IsPassage(neighbour)) {
                            continue;
                        }

                        int total = cost + _getCost(neighbour);
                        if (total <= max && total < costs.GetValueOrDefault(neighbour, int.MaxValue)) {
                            costs[neighbour] = total;
                            while (queue.Count <= total) {
                                queue.Add(new List<Vector2Int>());
                            }

                            queue[total].Add(neighbour);
                        }
                    }
                }
            }

            return costs;
        }

        private void Connect(Vector2Int current, Dictionary<Vector2Int, Vector2Int> next) {
            while (next.TryGetValue(current, out Vector2Int previous)) {
                Lines.Connect(current, previous);
                current = previous;
            }
        }
    }
}
