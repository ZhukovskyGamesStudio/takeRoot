using System;
using System.Collections.Generic;
using UnityEngine;

// Множество клеток карты одним массивом: когда разведан весь район, HashSet на каждое обновление тумана слишком медленный
public class CellMask {
    private readonly RectInt _area;
    private readonly bool[] _cells;

    public bool IsEmpty { get; private set; } = true;

    public CellMask(RectInt area) {
        _area = area;
        _cells = new bool[area.width * area.height];
    }

    public void Clear() {
        if (!IsEmpty) {
            Array.Clear(_cells, 0, _cells.Length);
            IsEmpty = true;
        }
    }

    public void Add(IEnumerable<Vector2Int> cells) {
        foreach (Vector2Int cell in cells) {
            if (_area.Contains(cell)) {
                _cells[(cell.y - _area.y) * _area.width + cell.x - _area.x] = true;
                IsEmpty = false;
            }
        }
    }

    public int Rows => _area.height;

    // row — от нижнего края карты
    public bool IsRowEqual(CellMask other, int row) => GetRow(row).SequenceEqual(other.GetRow(row));

    public void CopyRow(CellMask from, int row) {
        from.GetRow(row).CopyTo(GetRow(row));
        IsEmpty &= from.IsEmpty;
    }

    private Span<bool> GetRow(int row) => _cells.AsSpan(row * _area.width, _area.width);

    public bool Contains(int x, int y) {
        x -= _area.x;
        y -= _area.y;
        return x >= 0 && y >= 0 && x < _area.width && y < _area.height && _cells[y * _area.width + x];
    }
}
