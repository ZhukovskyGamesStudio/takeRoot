using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Разводки двух санузлов в общей стене иногда встречаются дважды, и труба замыкается в кольцо
    public static class DrainLoops {
        // Своя разводка — дерево, и уложенное раньше — тоже. Кольцо выходит, если они встретились дважды
        public static bool Has(Dictionary<Vector2Int, WireSides> taken, Dictionary<Vector2Int, WireSides> lines) {
            Dictionary<Vector2Int, WireSides> all = Join(taken, lines);
            // Всё это один кусок: концов у его клеток вдвое больше, чем стыков
            int sides = all.Values.Sum(v => StoreyMap.Steps.Count(s => (v & WireSidesExtensions.GetSide(s)) != 0));
            return sides / 2 >= all.Count;
        }

        // Убирает из новой разводки стыки, без которых всё по-прежнему сливается. Где концы приборов, сказано в ends
        public static void Open(Dictionary<Vector2Int, WireSides> taken, Dictionary<Vector2Int, WireSides> lines, HashSet<Vector2Int> ends) {
            foreach (Vector2Int cell in lines.Keys.OrderBy(c => c.x).ThenBy(c => c.y).ToList()) {
                foreach (Vector2Int step in new[] { Vector2Int.right, Vector2Int.up }) {
                    WireSides side = WireSidesExtensions.GetSide(step), back = WireSidesExtensions.GetSide(-step);
                    if ((lines[cell] & side) == 0 || (taken.GetValueOrDefault(cell) & side) != 0) {
                        continue;
                    }

                    lines[cell] &= ~side;
                    lines[cell + step] &= ~back;
                    if (!AreJoined(Join(taken, lines), cell, cell + step)) {
                        lines[cell] |= side;
                        lines[cell + step] |= back;
                    }
                }
            }

            CutStubs(taken, lines, ends);
        }

        // Разрезанное кольцо оставляет хвосты, по которым ничего не течёт
        private static void CutStubs(Dictionary<Vector2Int, WireSides> taken, Dictionary<Vector2Int, WireSides> lines, HashSet<Vector2Int> ends) {
            Queue<Vector2Int> queue = new(lines.Keys.OrderBy(c => c.x).ThenBy(c => c.y));
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                if (taken.ContainsKey(cell) || ends.Contains(cell) || !lines.TryGetValue(cell, out WireSides sides)) {
                    continue;
                }

                List<Vector2Int> steps = StoreyMap.Steps.Where(s => (sides & WireSidesExtensions.GetSide(s)) != 0).ToList();
                if (steps.Count > 1) {
                    continue;
                }

                lines.Remove(cell);
                foreach (Vector2Int step in steps) {
                    lines[cell + step] &= ~WireSidesExtensions.GetSide(-step);
                    queue.Enqueue(cell + step);
                }
            }
        }

        // Дальше своих клеток дойдём только по тем, что к ним примыкают
        private static Dictionary<Vector2Int, WireSides> Join(Dictionary<Vector2Int, WireSides> taken, Dictionary<Vector2Int, WireSides> lines) {
            Dictionary<Vector2Int, WireSides> all = lines.ToDictionary(l => l.Key, l => l.Value | taken.GetValueOrDefault(l.Key));
            Queue<Vector2Int> queue = new(all.Keys);
            while (queue.Count > 0) {
                foreach (Vector2Int near in GetNext(all, queue.Dequeue()).Where(c => !all.ContainsKey(c)).ToList()) {
                    all[near] = taken[near];
                    queue.Enqueue(near);
                }
            }

            return all;
        }

        private static bool AreJoined(Dictionary<Vector2Int, WireSides> lines, Vector2Int from, Vector2Int to) {
            HashSet<Vector2Int> seen = new() { from };
            Queue<Vector2Int> queue = new(seen);
            while (queue.Count > 0 && !seen.Contains(to)) {
                foreach (Vector2Int near in GetNext(lines, queue.Dequeue()).Where(seen.Add).ToList()) {
                    queue.Enqueue(near);
                }
            }

            return seen.Contains(to);
        }

        private static IEnumerable<Vector2Int> GetNext(Dictionary<Vector2Int, WireSides> lines, Vector2Int cell) {
            return StoreyMap.Steps.Where(s => (lines[cell] & WireSidesExtensions.GetSide(s)) != 0).Select(s => cell + s);
        }
    }
}
