using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Куда из клетки уходит провод или труба
    [Flags]
    public enum WireSides {
        None = 0,
        Up = 1,
        Right = 2,
        Down = 4,
        Left = 8
    }

    public static class WireSidesExtensions {
        public static void Connect(this Dictionary<Vector2Int, WireSides> lines, Vector2Int from, Vector2Int to) {
            lines[from] = lines.GetValueOrDefault(from) | GetSide(to - from);
            lines[to] = lines.GetValueOrDefault(to) | GetSide(from - to);
        }

        public static WireSides GetSide(Vector2Int step) {
            return step.x > 0 ? WireSides.Right : step.x < 0 ? WireSides.Left : step.y > 0 ? WireSides.Up : WireSides.Down;
        }
    }
}
