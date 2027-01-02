using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Крыша пропадает, когда в дом заглянули. Издали все дома снова под крышами.
// Если за домом стоит свой поселенец или туда навели курсор, просвечивает только то, что закрывает землю за домом
public class RoofsView {
    // Дома стоят всю игру, поэтому крыши ищем один раз
    private readonly Roof[] _roofs = Object.FindObjectsByType<Roof>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    private readonly HashSet<Vector2Int> _hiddenWalls = new();

    // Какие крыши пропадут, когда дорисуется туман под ними
    private readonly bool[] _isTransparent, _isGhost;
    private readonly bool[] _hasLandBehind;

    // Курсор, пролетевший над домом, ничего не меняет
    private const float HoverDelay = 0.2f, LeaveDelay = 0.4f;
    private readonly HashSet<int> _pointed = new(), _pointedNow = new();
    private float _pointedTime;

    public IEnumerable<Rect> OpaqueCovers => _roofs.Where(r => !r.IsTransparent).SelectMany(r => r.Covers);

    public RoofsView() {
        _isTransparent = new bool[_roofs.Length];
        _isGhost = new bool[_roofs.Length];
        _hasLandBehind = _roofs.Select(HasLandBehind).ToArray();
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
            Roof roof = _roofs[i];
            _isTransparent[i] = !isFar && (settlers.Any(roof.House.Contains) || IsSeenInside(roof, openedCells, opaqueCells));
            _isGhost[i] = !_isTransparent[i] && _hasLandBehind[i] && (_pointed.Contains(i) || !isFar && settlers.Any(roof.LandBehind.Contains));
            yield return null;
        }
    }

    // Дома, за которые смотрит игрок. true — их стало больше или меньше. null — курсор не на земле
    public bool PointAt(Vector2Int? cursor, CellMask openedCells) {
        _pointedNow.Clear();
        if (cursor.HasValue) {
            for (int i = 0; i < _roofs.Length; i++) {
                if (_roofs[i].LandBehind.Contains(cursor.Value) && _hasLandBehind[i] && openedCells.Overlaps(_roofs[i].LandBehind)) {
                    _pointedNow.Add(i);
                }
            }
        }

        if (_pointedNow.SetEquals(_pointed)) {
            _pointedTime = 0f;
            return false;
        }

        _pointedTime += Time.unscaledDeltaTime;
        if (_pointedTime < (_pointedNow.Count > 0 ? HoverDelay : LeaveDelay)) {
            return false;
        }

        _pointedTime = 0f;
        _pointed.Clear();
        _pointed.UnionWith(_pointedNow);
        return true;
    }

    // Вокруг верхних этажей и подвалов на карте пусто, а за крыльцом стоит сам дом
    private bool HasLandBehind(Roof roof) => !Storeys.IsUpper(roof.House.yMin) && !Storeys.IsUnderground(roof.House.yMin) && !_roofs.Any(other => IsAttached(roof, other));

    private static bool IsAttached(Roof porch, Roof house) =>
        house != porch && Mathf.Abs(house.House.yMin - porch.House.yMax) <= 1 && house.House.xMin < porch.House.xMax && porch.House.xMin < house.House.xMax;

    // Поменяется ли хоть одна крыша
    public bool IsChanged => _roofs.Where((r, i) => r.IsTransparent != _isTransparent[i] || r.IsGhost != _isGhost[i]).Any();

    public void ShowTransparency(CellMask explored) {
        for (int i = 0; i < _roofs.Length; i++) {
            _roofs[i].IsTransparent = _isTransparent[i];
            _roofs[i].ShowGhost(_isGhost[i], explored);
        }
    }

    // Клетки, поверх которых нарисованы крыша и передняя стена дома, который уже видели хотя бы краем
    public void AddCoveredCells(CellMask seenCells, CellMask explored, CellMask covered) {
        for (int i = 0; i < _roofs.Length; i++) {
            Roof roof = _roofs[i];
            if (_isTransparent[i] || !seenCells.Overlaps(roof.House) && !(_hasLandBehind[i] && seenCells.Overlaps(roof.LandBehind))) {
                continue;
            }

            covered.Add(roof.GetCellsWithWalls(_isGhost[i]));
            if (_isGhost[i]) {
                AddUnexplored(roof.LandBehind, explored, covered);
            }
        }
    }

    private static void AddUnexplored(RectInt land, CellMask explored, CellMask covered) {
        foreach (Vector2Int cell in land.allPositionsWithin) {
            if (!explored.Contains(cell)) {
                covered.Set(cell, true);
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
