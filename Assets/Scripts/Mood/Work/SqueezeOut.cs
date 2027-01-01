using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Мебель легко поставить так, что поселенец окажется за ней, как в загоне. Простоять там всю игру он не должен:
    // протискивается мимо вещей на ближайшее свободное место. Сквозь стены и двери не пролезет
    public class SqueezeOut : IUpdatable {
        private const float CheckInterval = 5f;
        private const int PocketSize = 16, MaxThickness = 4;

        private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private readonly IUpdateService _update;
        private readonly IGridService _grid;
        private readonly IPathfindService _pathfind;
        private float _nextCheck;

        public SqueezeOut(IUpdateService update, IGridService grid, IPathfindService pathfind, INetworkService network) {
            _update = update;
            _grid = grid;
            _pathfind = pathfind;
            if (network.IsHost) {
                _update.Register(this);
            }
        }

        public void Update() {
            if (Time.time < _nextCheck) {
                return;
            }

            _nextCheck = Time.time + CheckInterval;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (!settler.IsReady || settler.Data.Dead || settler.Mover.IsMoving || settler.Data.needs.Value.Energy.isSleeping) {
                    continue;
                }

                HashSet<Vector2Int> pocket = FindPocket(settler.PosOnGrid);
                if (pocket != null && FindExit(pocket, settler.PosOnGrid) is { } exit) {
                    settler.TeleportToPos((Vector2)exit);
                }
            }
        }

        public void Dispose() => _update.Unregister(this);

        // Клетки, из которых не выйти. null, если места вокруг достаточно
        private HashSet<Vector2Int> FindPocket(Vector2Int start) {
            HashSet<Vector2Int> cells = new() { start };
            Queue<Vector2Int> queue = new(cells);
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int side in Sides) {
                    if (!_grid.IsOccupiedPos((Vector2)(cell + side)) && cells.Add(cell + side)) {
                        queue.Enqueue(cell + side);
                    }
                }

                if (cells.Count >= PocketSize) {
                    return null;
                }
            }

            return cells;
        }

        private Vector2Int? FindExit(HashSet<Vector2Int> pocket, Vector2Int from) {
            HashSet<Vector2Int> doors = _grid.Obstacles.Where(o => o.BlocksView).SelectMany(o => Enumerable.Range(0, o.SizeX).Select(x => new Vector2Int(o.X + x, o.Y))).ToHashSet();
            HashSet<Vector2Int> seen = new(pocket);
            List<Vector2Int> edge = pocket.OrderBy(c => (c - from).sqrMagnitude).ToList();
            // Лестничная площадка тоже тесная, но с неё есть ход, и область у неё общая с домом
            int region = _pathfind.GetRegion(from);
            for (int depth = 0; depth <= MaxThickness; depth++) {
                List<Vector2Int> next = new();
                foreach (Vector2Int cell in edge.SelectMany(c => Sides.Select(s => c + s))) {
                    if (_grid.IsWall((Vector2)cell) || doors.Contains(cell) || !seen.Add(cell)) {
                        continue;
                    }

                    if (!_grid.IsOccupiedPos((Vector2)cell) && _pathfind.GetRegion(cell) != region && FindPocket(cell) == null) {
                        return cell;
                    }

                    next.Add(cell);
                }

                edge = next;
            }

            return null;
        }
    }
}
