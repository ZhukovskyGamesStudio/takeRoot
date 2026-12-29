using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Место ввода в наружной стене первого этажа: не под дверью, не у тамбура и не вплотную к чужому вводу
    public static class InletPlacer {
        private const int ToOther = 2;

        public static Vector2Int? Find(HousePlan house, RectInt bounds, Side side, Func<Vector2Int, float> getScore) {
            return GetPlaces(house, bounds, side).OrderBy(getScore).ThenBy(c => c.x).ThenBy(c => c.y).Cast<Vector2Int?>().FirstOrDefault();
        }

        public static IEnumerable<Vector2Int> GetPlaces(HousePlan house, RectInt bounds, Side side) {
            Vector2Int outside = GetOutside(side), along = new(Mathf.Abs(outside.y), Mathf.Abs(outside.x));
            Vector2Int first = new(side == Side.East ? bounds.xMax - 1 : bounds.xMin, side == Side.North ? bounds.yMax - 1 : bounds.yMin);
            // Углы не берём
            return Enumerable.Range(1, Mathf.Max(0, (along.x > 0 ? bounds.width : bounds.height) - 2)).Select(i => first + along * i)
                .Where(c => IsFree(house, c, outside, along) && !house.Inlets.Any(i => i.Side == side && Mathf.Abs(i.Position.x - c.x) + Mathf.Abs(i.Position.y - c.y) < ToOther));
        }

        public static Vector2Int GetOutside(Side side) => side switch { Side.North => Vector2Int.up, Side.West => Vector2Int.left, Side.East => Vector2Int.right, _ => Vector2Int.down };

        private static bool IsFree(HousePlan house, Vector2Int cell, Vector2Int outside, Vector2Int along) {
            for (int i = -1; i <= 1; i++) {
                Vector2Int near = cell + along * i;
                if (!house.Walls.Contains(near) || house.IsInside(near + outside) || house.IsInside(near + outside * 2)) {
                    return false;
                }
            }

            return true;
        }
    }
}
