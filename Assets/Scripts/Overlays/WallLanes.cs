using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Где в общих стенах лежат линии одной квартиры: в каждой стене со своей стороны. Там, где соседей нет, линия идёт посередине
public class WallLanes {
    private readonly Dictionary<Vector2Int, Vector2Int> _shifts = new();
    private readonly Dictionary<Vector2Int, WireSides> _lines;
    private readonly HashSet<Vector2Int> _others, _rooms;
    private readonly Vector2 _middle;

    // others — клетки, где идут такие же линии соседей
    public WallLanes(HouseStorey storey, Dictionary<Vector2Int, WireSides> lines, HashSet<Vector2Int> others) {
        _lines = lines;
        _others = others;
        _rooms = storey.House.Rooms.Where(r => r.Flat == storey.Flat).SelectMany(r => r.Cells).ToHashSet();
        _middle = storey.Middle;
        foreach (Vector2Int cell in lines.Keys) {
            AddRun(cell, Vector2Int.up, Vector2Int.right);
            AddRun(cell, Vector2Int.right, Vector2Int.up);
        }
    }

    // -1, 0 или 1: куда сдвинуты отвесные и лежачие трубы этой клетки
    public Vector2Int Get(Vector2Int cell) => _shifts.GetValueOrDefault(cell);

    // Прямой кусок трубы сдвигается целиком, иначе посреди стены выходит ступенька
    private void AddRun(Vector2Int start, Vector2Int along, Vector2Int aside) {
        WireSides ahead = WireSidesExtensions.GetSide(along), back = WireSidesExtensions.GetSide(-along);
        if ((_lines[start] & ahead) == 0 || (_lines[start] & back) != 0) {
            return;
        }

        List<Vector2Int> run = new() { start };
        while ((_lines[run[^1]] & ahead) != 0 && _lines.ContainsKey(run[^1] + along)) {
            run.Add(run[^1] + along);
        }

        if (!run.Any(_others.Contains)) {
            return;
        }

        int side = System.Math.Sign(run.Count(c => _rooms.Contains(c + aside)) - run.Count(c => _rooms.Contains(c - aside)));
        if (side == 0) {
            side = Vector2.Dot(_middle - start, aside) < 0f ? -1 : 1;
        }

        run.ForEach(c => _shifts[c] = _shifts.GetValueOrDefault(c) + aside * side);
    }
}
