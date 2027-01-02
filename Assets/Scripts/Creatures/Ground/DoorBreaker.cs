using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace Survival {
    // Великан выносит дверь: проём остаётся открытым навсегда
    public class DoorBreaker {
        private readonly IGridService _grid;

        public DoorBreaker(IGridService grid) {
            _grid = grid;
        }

        public bool TryBreak(Vector2 near, float radius) {
            GridObject door = FindDoors().Where(d => Vector2.Distance(GetCenter(d), near) <= radius).OrderBy(d => Vector2.Distance(GetCenter(d), near)).FirstOrDefault();
            if (door == null) {
                return false;
            }

            Break(door);
            return true;
        }

        public void BreakAll(HashSet<Vector2Int> cells) {
            foreach (GridObject door in FindDoors().Where(d => cells.Contains(new Vector2Int(d.X, d.Y))).ToList()) {
                Break(door);
            }
        }

        private IEnumerable<GridObject> FindDoors() => _grid.Obstacles.Where(o => o != null && o.BlocksView && !o.IsWall);

        private static Vector2 GetCenter(GridObject door) => GetMiddle(door.OccupiedCells.ToList());

        private static Vector2 GetMiddle(List<Vector2Int> cells) => (Vector2)(cells[0] + cells[^1]) / 2f;

        private static void Break(GridObject door) {
            if (door.TryGetComponent(out NetworkObject network) && network.IsSpawned) {
                network.Despawn();
            } else {
                Object.Destroy(door.gameObject);
            }
        }
    }
}
