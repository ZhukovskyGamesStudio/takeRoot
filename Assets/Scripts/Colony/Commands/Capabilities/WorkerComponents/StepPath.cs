using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Путь для передачи по сети: шаг на соседнюю клетку занимает один байт
public static class StepPath {
    private const byte Jump = byte.MaxValue;

    public static byte[] Pack(List<Vector2> path) {
        if (path == null || path.Count == 0) {
            return Array.Empty<byte>();
        }

        using SharedWriter writer = new();
        Vector2Int last = Vector2Int.RoundToInt(path[0]);
        writer.Write(last);
        for (int i = 1; i < path.Count; i++) {
            Vector2Int cell = Vector2Int.RoundToInt(path[i]), step = cell - last;
            last = cell;
            if (Mathf.Abs(step.x) <= 1 && Mathf.Abs(step.y) <= 1) {
                writer.Write((byte)((step.x + 1) * 3 + step.y + 1));
            } else {
                // Лестница: следующий этаж на карте далеко
                writer.Write(Jump);
                writer.Write(cell);
            }
        }

        return writer.Take();
    }

    public static List<Vector2> Unpack(byte[] data) {
        if (data.Length == 0) {
            return null;
        }

        using SharedReader reader = new(data);
        Stream stream = reader.BaseStream;
        Vector2Int cell = reader.ReadCell();
        List<Vector2> path = new() { cell };
        while (stream.Position < stream.Length) {
            byte step = reader.ReadByte();
            cell = step == Jump ? reader.ReadCell() : cell + new Vector2Int(step / 3 - 1, step % 3 - 1);
            path.Add(cell);
        }

        return path;
    }
}
