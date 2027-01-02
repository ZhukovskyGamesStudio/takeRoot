using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Одна из четырёх сторон квартала: где на ней кончается земля и насколько она косая
    public class BlockEdge {
        private const int Missing = int.MinValue;

        public readonly Side Side;
        private readonly BlockField _land;
        private readonly int[] _ends;

        // Метров вглубь на метр вдоль стороны
        public float Slope { get; }
        public int From { get; }
        public int To { get; }
        public int Length => To - From;

        // Вдоль стороны дом стоит длинной стороной к нам
        public bool IsAlongX => Side is Side.North or Side.South;

        public BlockEdge(BlockField land, Side side) {
            _land = land;
            Side = side;
            int length = IsAlongX ? land.Width : land.Height, depth = IsAlongX ? land.Height : land.Width;
            bool isFar = side is Side.North or Side.East;
            _ends = Enumerable.Repeat(Missing, length).ToArray();
            for (int i = 0; i < length; i++) {
                for (int j = 0; j < depth; j++) {
                    int at = isFar ? depth - 1 - j : j;
                    if (land.Cells[IsAlongX ? at * land.Width + i : i * land.Width + at]) {
                        _ends[i] = at + (isFar ? 1 : 0) + Min(!IsAlongX);
                        break;
                    }
                }
            }

            List<int> found = Enumerable.Range(0, length).Where(i => _ends[i] != Missing).ToList();
            From = found[0] + Min(IsAlongX);
            To = found[^1] + 1 + Min(IsAlongX);

            // По краям сторона уже заворачивает за угол
            int trim = found.Count / 6;
            List<int> middle = found.GetRange(trim, found.Count - 2 * trim);
            double averageX = middle.Average(), averageY = middle.Average(i => (double)_ends[i]);
            Slope = (float)(middle.Sum(i => (i - averageX) * (_ends[i] - averageY)) / System.Math.Max(1, middle.Sum(i => (i - averageX) * (i - averageX))));
        }

        private int Min(bool isX) => isX ? _land.Min.x : _land.Min.y;

        // Прямоугольник вплотную к отступу от стороны. null — на этом месте она изгибается сильнее maxStep
        public RectInt? Place(int from, int length, int depth, int setback, int maxStep, int overhang = 0) {
            int first = from - Min(IsAlongX), last = first + length;
            if (first < 0 || last > _ends.Length) {
                return null;
            }

            int min = int.MaxValue, max = Missing;
            for (int i = first; i < last; i++) {
                if (_ends[i] == Missing) {
                    return null;
                }

                min = Mathf.Min(min, _ends[i]);
                max = Mathf.Max(max, _ends[i]);
            }

            if (max - min > maxStep) {
                return null;
            }

            // Верх дома, стоящего торцом, тоже не заходит на улицу
            for (int i = last; !IsAlongX && i < Mathf.Min(last + overhang, _ends.Length) && _ends[i] != Missing; i++) {
                min = Mathf.Min(min, _ends[i]);
                max = Mathf.Max(max, _ends[i]);
            }

            return Side switch {
                Side.North => new RectInt(from, min - Mathf.Max(setback, overhang) - depth, length, depth),
                Side.South => new RectInt(from, max + setback, length, depth),
                Side.West => new RectInt(max + setback, from, depth, length),
                _ => new RectInt(min - setback - depth, from, depth, length)
            };
        }

        public static Side GetOpposite(Side side) => side switch {
            Side.North => Side.South,
            Side.South => Side.North,
            Side.West => Side.East,
            _ => Side.West
        };

        public static Vector2Int GetNormal(Side side) => side switch {
            Side.North => Vector2Int.up,
            Side.South => Vector2Int.down,
            Side.West => Vector2Int.left,
            _ => Vector2Int.right
        };

        // Полоса перед стеной дома с этой стороны
        public static RectInt GetStrip(RectInt area, Side side, int depth) => side switch {
            Side.North => new RectInt(area.xMin, area.yMax, area.width, depth),
            Side.South => new RectInt(area.xMin, area.yMin - depth, area.width, depth),
            Side.West => new RectInt(area.xMin - depth, area.yMin, depth, area.height),
            _ => new RectInt(area.xMax, area.yMin, depth, area.height)
        };
    }
}
