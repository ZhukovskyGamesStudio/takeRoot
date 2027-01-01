using System;
using System.Collections.Generic;
using UnityEngine;

// Множество клеток карты одним массивом: когда разведан весь район, HashSet на каждое обновление тумана слишком медленный
public class CellMask {
    private readonly RectInt _area;
    private readonly bool[] _cells;

    // Ряды, где может что-то быть. На карте с девятиэтажками их тысячи, а разведано немного
    private readonly bool[] _isRowUsed;

    public bool IsEmpty { get; private set; } = true;

    public CellMask(RectInt area) {
        _area = area;
        _cells = new bool[area.width * area.height];
        _isRowUsed = new bool[area.height];
    }

    public void Clear() {
        if (!IsEmpty) {
            Array.Clear(_cells, 0, _cells.Length);
            Array.Clear(_isRowUsed, 0, _isRowUsed.Length);
            IsEmpty = true;
        }
    }

    public void Add(IEnumerable<Vector2Int> cells) {
        foreach (Vector2Int cell in cells) {
            Set(cell, true);
        }
    }

    public void Add(RectInt cells) {
        int left = Mathf.Max(cells.xMin, _area.xMin), width = Mathf.Min(cells.xMax, _area.xMax) - left;
        for (int y = Mathf.Max(cells.yMin, _area.yMin); width > 0 && y < Mathf.Min(cells.yMax, _area.yMax); y++) {
            Array.Fill(_cells, true, GetIndex(left, y), width);
            _isRowUsed[y - _area.y] = true;
            IsEmpty = false;
        }
    }

    public void Set(Vector2Int cell, bool isInside) {
        if (_area.Contains(cell)) {
            _cells[GetIndex(cell.x, cell.y)] = isInside;
            _isRowUsed[cell.y - _area.y] |= isInside;
            IsEmpty &= !isInside;
        }
    }

    // Ряд клеток, по биту на каждую
    public class Row {
        public int Number;
        public byte[] Cells;
    }

    public IEnumerable<Row> UsedRows {
        get {
            for (int row = 0; row < _area.height; row++) {
                if (_isRowUsed[row]) {
                    yield return new Row { Number = row, Cells = Pack(row) };
                }
            }
        }
    }

    private byte[] Pack(int row) {
        byte[] packed = new byte[(_area.width + 7) / 8];
        int start = row * _area.width;
        for (int i = 0; i < _area.width; i++) {
            if (_cells[start + i]) {
                packed[i / 8] |= (byte)(1 << i % 8);
            }
        }

        return packed;
    }

    public IEnumerable<Vector2Int> GetCells(Row row) {
        for (int i = 0; i < _area.width; i++) {
            if ((row.Cells[i / 8] & 1 << i % 8) != 0) {
                yield return new Vector2Int(_area.x + i, _area.y + row.Number);
            }
        }
    }

    public int Rows => _area.height;

    // row — от нижнего края карты
    public bool IsRowUsed(int row) => _isRowUsed[row];

    public bool IsRowEqual(CellMask other, int row) => !_isRowUsed[row] && !other._isRowUsed[row] || GetRow(row).SequenceEqual(other.GetRow(row));

    public void CopyRow(CellMask from, int row) {
        if (_isRowUsed[row] || from._isRowUsed[row]) {
            from.GetRow(row).CopyTo(GetRow(row));
            _isRowUsed[row] = from._isRowUsed[row];
            IsEmpty &= !_isRowUsed[row];
        }
    }

    // Добавляет к ряду тот же ряд другого множества, а с with — только общие клетки ряда fromRow
    public void AddRow(int row, CellMask from, int fromRow, CellMask with = null) {
        if (!from._isRowUsed[fromRow] || with != null && !with._isRowUsed[fromRow]) {
            return;
        }

        int target = row * _area.width, source = fromRow * _area.width;
        for (int x = 0; x < _area.width; x++) {
            _cells[target + x] |= from._cells[source + x] && (with == null || with._cells[source + x]);
        }

        _isRowUsed[row] = true;
        IsEmpty = false;
    }

    // Есть ли хоть одна клетка внутри
    public bool Overlaps(RectInt cells) {
        int left = Mathf.Max(cells.xMin, _area.xMin), width = Mathf.Min(cells.xMax, _area.xMax) - left;
        for (int y = Mathf.Max(cells.yMin, _area.yMin); width > 0 && y < Mathf.Min(cells.yMax, _area.yMax); y++) {
            if (_isRowUsed[y - _area.y] && Array.IndexOf(_cells, true, GetIndex(left, y), width) >= 0) {
                return true;
            }
        }

        return false;
    }

    private Span<bool> GetRow(int row) => _cells.AsSpan(row * _area.width, _area.width);

    public bool Contains(Vector2Int cell) => Contains(cell.x, cell.y);

    public bool Contains(int x, int y) {
        x -= _area.x;
        y -= _area.y;
        return x >= 0 && y >= 0 && x < _area.width && y < _area.height && _cells[y * _area.width + x];
    }

    private int GetIndex(int x, int y) => (y - _area.y) * _area.width + x - _area.x;
}
