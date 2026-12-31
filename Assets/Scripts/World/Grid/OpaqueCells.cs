using System.Collections.Generic;
using UnityEngine;

// Клетки, за которые не видно и куда не проходит свет: стены и закрытые двери
public class OpaqueCells {
    private readonly IGridService _grid;
    private readonly HashSet<Vector2Int> _walls;
    private readonly HashSet<Vector2Int> _all;
    private HashSet<Vector2Int> _blockers = new();

    public OpaqueCells(IGridService grid) {
        _grid = grid;
        // Стены домов за игру не меняются
        _walls = new HashSet<Vector2Int>(grid.Walls);
        _all = new HashSet<Vector2Int>(_walls);
    }

    public HashSet<Vector2Int> All => _all;

    public bool Contains(Vector2Int cell) => _all.Contains(cell);

    // Клетки, которые с прошлого раза закрылись или открылись
    public List<Vector2Int> FindChanged() {
        HashSet<Vector2Int> blockers = new();
        foreach (GridObject blocker in _grid.ViewBlockers) {
            // Спрайт двери выше стены, но проём закрывает только нижний ряд клеток
            for (int x = 0; x < blocker.SizeX; x++) {
                blockers.Add(new Vector2Int(blocker.X + x, blocker.Y));
            }
        }

        List<Vector2Int> changed = new();
        AddMissing(_blockers, blockers, changed);
        AddMissing(blockers, _blockers, changed);
        _blockers = blockers;
        foreach (Vector2Int cell in changed) {
            if (!_all.Add(cell)) {
                _all.Remove(cell);
            }
        }

        return changed;
    }

    private void AddMissing(HashSet<Vector2Int> cells, HashSet<Vector2Int> from, List<Vector2Int> missing) {
        foreach (Vector2Int cell in cells) {
            if (!from.Contains(cell) && !_walls.Contains(cell)) {
                missing.Add(cell);
            }
        }
    }
}
