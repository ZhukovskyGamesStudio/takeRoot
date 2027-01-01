using UnityEngine;

namespace Survival {
    // Случайность, которая зависит только от места: на одном сиде город всегда одинаков
    public static class CellHash {
        public static uint Get(Vector2Int cell, int salt = 0) {
            uint hash = unchecked((uint)(cell.x * 73856093 ^ cell.y * 19349663 ^ salt * 83492791));
            hash = unchecked((hash ^ hash >> 16) * 0x45d9f3b);
            return hash ^ hash >> 16;
        }

        // От нуля до единицы
        public static float GetShare(Vector2Int cell) => (Get(cell) & 0xffff) / 65536f;
    }
}
