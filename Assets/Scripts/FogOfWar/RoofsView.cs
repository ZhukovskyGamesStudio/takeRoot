using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Крыша пропадает, когда в дом заглянули или за ним стоит свой поселенец. Издали все дома снова под крышами
public class RoofsView {
    // Дома стоят всю игру, поэтому крыши ищем один раз
    private readonly Roof[] _roofs = Object.FindObjectsByType<Roof>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    private readonly HashSet<Vector2Int> _hiddenWalls = new();

    // Какие крыши пропадут, когда дорисуется туман под ними
    private readonly bool[] _isTransparent;

    public IEnumerable<Rect> OpaqueCovers => _roofs.Where(r => !r.IsTransparent).Select(r => r.Cover);

    public RoofsView() {
        _isTransparent = new bool[_roofs.Length];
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

    public IEnumerator UpdateTransparency(CellMask openedCells, OpaqueCells opaqueCells, List<Vector2Int> settlers, bool isFar) {
        for (int i = 0; i < _roofs.Length; i++) {
            RectInt cells = _roofs[i].Cells;
            _isTransparent[i] = !isFar && (settlers.Any(cells.Contains) || IsSeenInside(_roofs[i], openedCells, opaqueCells));
            yield return null;
        }
    }

    // Поменяется ли хоть одна крыша
    public bool IsChanged => _roofs.Where((r, i) => r.IsTransparent != _isTransparent[i]).Any();

    public void ShowTransparency() {
        for (int i = 0; i < _roofs.Length; i++) {
            _roofs[i].IsTransparent = _isTransparent[i];
        }
    }

    // Клетки, поверх которых нарисованы крыша и передняя стена дома, который уже видели хотя бы краем
    public void AddCoveredCells(CellMask seenCells, CellMask covered) {
        for (int i = 0; i < _roofs.Length; i++) {
            if (!_isTransparent[i] && seenCells.Overlaps(_roofs[i].House)) {
                covered.Add(_roofs[i].CellsWithWalls);
            }
        }
    }

    // Верхние этажи, в которые заглянули. Вокруг них на карте пусто, и туман там не нужен
    public IEnumerable<RectInt> OpenedUpperStoreys => _roofs.Where((r, i) => _isTransparent[i] && Storeys.IsUpper(r.House.yMin)).Select(r => r.CellsUnderWalls);

    public void Animate(int shownStorey) {
        foreach (Roof roof in _roofs) {
            roof.Animate(shownStorey);
        }
    }

    private static bool IsSeenInside(Roof roof, CellMask openedCells, OpaqueCells opaqueCells) {
        if (!openedCells.Overlaps(roof.House)) {
            return false;
        }

        foreach (Vector2Int cell in roof.House.allPositionsWithin) {
            if (openedCells.Contains(cell) && !opaqueCells.Contains(cell)) {
                return true;
            }
        }

        return false;
    }
}
