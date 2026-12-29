using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Разводка под полом первого этажа: прямая магистраль вдоль дома и от неё под прямым углом ответвления
    public static class UnderFloor {
        // trunk — где поперёк дома лежит магистраль
        public static void LayComb(Dictionary<Vector2Int, WireSides> lines, bool isAlongY, int trunk, IReadOnlyCollection<Vector2Int> ends) {
            foreach (Vector2Int end in ends) {
                LayStraight(lines, end, At(GetAlong(end)));
            }

            LayStraight(lines, At(ends.Min(GetAlong)), At(ends.Max(GetAlong)));

            int GetAlong(Vector2Int cell) => isAlongY ? cell.y : cell.x;
            Vector2Int At(int along) => isAlongY ? new Vector2Int(trunk, along) : new Vector2Int(along, trunk);
        }

        // Магистраль там, где ответвления к ней короче всего
        public static int GetTrunk(bool isAlongY, IEnumerable<Vector2Int> ends) {
            List<int> across = ends.Select(e => isAlongY ? e.x : e.y).OrderBy(a => a).ToList();
            return across[across.Count / 2];
        }

        private static void LayStraight(Dictionary<Vector2Int, WireSides> lines, Vector2Int from, Vector2Int to) {
            lines.TryAdd(from, WireSides.None);
            Vector2Int step = new(System.Math.Sign(to.x - from.x), System.Math.Sign(to.y - from.y));
            for (Vector2Int cell = from; cell != to; cell += step) {
                lines.Connect(cell, cell + step);
            }
        }
    }
}
