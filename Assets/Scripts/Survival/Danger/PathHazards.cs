using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Клетки, которые поселенцы обходят, пока есть другая дорога: известные аномалии и берлога
    public static class PathHazards {
        private const float Cost = 40f;

        private static readonly Dictionary<object, HashSet<Vector2Int>> Owners = new();
        private static readonly HashSet<Vector2Int> Cells = new();

        // Меняется вместе с опасными местами: сохранённые пути надо забыть
        public static int Version { get; private set; }

        public static bool HasAny => Cells.Count > 0;

        public static float GetCost(int x, int y) => Cells.Count > 0 && Cells.Contains(new Vector2Int(x, y)) ? Cost : 0f;

        public static bool IsHazard(Vector2Int cell) => Cells.Contains(cell);

        public static void Set(object owner, IEnumerable<Vector2Int> cells) {
            Owners[owner] = new HashSet<Vector2Int>(cells);
            Rebuild();
        }

        public static void Remove(object owner) {
            if (Owners.Remove(owner)) {
                Rebuild();
            }
        }

        // Статика переживает возврат в меню, а новая партия начинается чистой
        public static void Clear() {
            Owners.Clear();
            Rebuild();
        }

        private static void Rebuild() {
            Cells.Clear();
            foreach (HashSet<Vector2Int> cells in Owners.Values) {
                Cells.UnionWith(cells);
            }

            Version++;
        }
    }
}
