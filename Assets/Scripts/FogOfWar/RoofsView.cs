using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Крыша пропадает, когда в дом заглянули или за ним стоит свой поселенец. Издали все дома снова под крышами
public class RoofsView {
    private Roof[] _roofs = System.Array.Empty<Roof>();
    private readonly HashSet<Vector2Int> _hiddenWalls = new();

    public IEnumerable<Rect> OpaqueCovers => _roofs.Where(r => !r.IsTransparent).Select(r => r.Cover);

    public void FindRoofs() {
        _roofs = Object.FindObjectsByType<Roof>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        _hiddenWalls.Clear();
        foreach (Roof roof in _roofs) {
            foreach (Vector2Int cell in roof.House.allPositionsWithin) {
                if (cell.y > roof.House.yMin) {
                    _hiddenWalls.Add(cell);
                }
            }
        }
    }

    // Все стены дома, кроме передней, закрыты крышей и передней стеной
    public bool IsWallHidden(Vector2Int cell) => _hiddenWalls.Contains(cell);

    // Возвращает, поменялась ли хоть одна крыша
    public bool UpdateTransparency(HashSet<Vector2Int> openedCells, HashSet<Vector2Int> blockingViews, List<Vector2Int> settlers, bool isFar) {
        bool isChanged = false;
        foreach (Roof roof in _roofs) {
            bool isTransparent = !isFar && (settlers.Any(roof.Cells.Contains) || IsSeenInside(roof, openedCells, blockingViews));
            isChanged |= roof.IsTransparent != isTransparent;
            roof.IsTransparent = isTransparent;
        }

        return isChanged;
    }

    // Клетки, поверх которых нарисованы крыша и передняя стена дома, который уже видели хотя бы краем
    public IEnumerable<Vector2Int> CellsCoveredByRoofs(HashSet<Vector2Int> seenCells) {
        foreach (Roof roof in _roofs) {
            if (roof.IsTransparent || !IsSeen(roof.House, seenCells)) {
                continue;
            }

            foreach (Vector2Int cell in roof.CellsWithWalls.allPositionsWithin) {
                yield return cell;
            }
        }
    }

    // Верхние этажи, в которые заглянули. Вокруг них на карте пусто, и туман там не нужен
    public IEnumerable<RectInt> OpenedUpperStoreys => _roofs.Where(r => r.IsTransparent && Storeys.IsUpper(r.House.yMin)).Select(r => r.CellsUnderWalls);

    public void Animate(int shownStorey) {
        foreach (Roof roof in _roofs) {
            roof.Animate(shownStorey);
        }
    }

    private static bool IsSeen(RectInt house, HashSet<Vector2Int> seenCells) {
        foreach (Vector2Int cell in house.allPositionsWithin) {
            if (seenCells.Contains(cell)) {
                return true;
            }
        }

        return false;
    }

    private static bool IsSeenInside(Roof roof, HashSet<Vector2Int> openedCells, HashSet<Vector2Int> blockingViews) {
        foreach (Vector2Int cell in roof.House.allPositionsWithin) {
            if (openedCells.Contains(cell) && !blockingViews.Contains(cell)) {
                return true;
            }
        }

        return false;
    }
}
