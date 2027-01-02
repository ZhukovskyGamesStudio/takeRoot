using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Кусок земли клетками по метру. Расстояния считаются квадратом, а не кругом: дома стоят ровно по сторонам карты
    public class BlockField {
        public readonly Vector2Int Min;
        public readonly int Width, Height;
        public readonly bool[] Cells;

        public BlockField(Vector2Int min, int width, int height) {
            Min = min;
            Width = width;
            Height = height;
            Cells = new bool[width * height];
        }

        public BlockField CreateEmpty() => new(Min, Width, Height);

        public bool Has(int x, int y) => x >= Min.x && y >= Min.y && x < Min.x + Width && y < Min.y + Height && Cells[(y - Min.y) * Width + x - Min.x];

        public int Count() => Cells.Count(c => c);

        public RectInt Bounds {
            get {
                int left = Width, right = 0, bottom = Height, top = 0;
                for (int i = 0; i < Cells.Length; i++) {
                    if (Cells[i]) {
                        left = Mathf.Min(left, i % Width);
                        right = Mathf.Max(right, i % Width + 1);
                        bottom = Mathf.Min(bottom, i / Width);
                        top = Mathf.Max(top, i / Width + 1);
                    }
                }

                return right == 0 ? new RectInt(Min, Vector2Int.zero) : new RectInt(Min.x + left, Min.y + bottom, right - left, top - bottom);
            }
        }

        public Vector2 GetCenter() {
            double x = 0, y = 0, count = 0;
            for (int i = 0; i < Cells.Length; i++) {
                if (Cells[i]) {
                    x += i % Width + 0.5;
                    y += i / Width + 0.5;
                    count++;
                }
            }

            return Min + new Vector2((float)(x / count), (float)(y / count));
        }

        public BlockField Select(Func<int, bool> isChosen) {
            BlockField result = CreateEmpty();
            for (int i = 0; i < Cells.Length; i++) {
                result.Cells[i] = isChosen(i);
            }

            return result;
        }

        public void Fill(RectInt area, bool value = true) {
            for (int y = Mathf.Max(area.yMin, Min.y); y < Mathf.Min(area.yMax, Min.y + Height); y++) {
                for (int x = Mathf.Max(area.xMin, Min.x); x < Mathf.Min(area.xMax, Min.x + Width); x++) {
                    Cells[(y - Min.y) * Width + x - Min.x] = value;
                }
            }
        }

        // За краем поля пусто
        public BlockField Dilate(int by) => Sweep(Sweep(this, by, true), by, false);

        // За краем поля занято
        public BlockField Erode(int by) => Select(i => !Cells[i]).Dilate(by).Invert();

        public BlockField Invert() => Select(i => !Cells[i]);

        private static BlockField Sweep(BlockField source, int by, bool isAlongX) {
            BlockField result = source.CreateEmpty();
            int lines = isAlongX ? source.Height : source.Width, length = isAlongX ? source.Width : source.Height, step = isAlongX ? 1 : source.Width;
            for (int line = 0; line < lines; line++) {
                int start = isAlongX ? line * source.Width : line, last = -by - 1;
                for (int i = 0; i < length; i++) {
                    last = source.Cells[start + i * step] ? i : last;
                    result.Cells[start + i * step] = i - last <= by;
                }

                last = length + by + 1;
                for (int i = length - 1; i >= 0; i--) {
                    last = source.Cells[start + i * step] ? i : last;
                    result.Cells[start + i * step] |= last - i <= by;
                }
            }

            return result;
        }

        public List<BlockField> FindParts(int minCells) {
            bool[] isOpen = (bool[])Cells.Clone();
            List<BlockField> parts = new();
            Stack<int> stack = new();
            List<int> found = new();
            for (int start = 0; start < isOpen.Length; start++) {
                if (!isOpen[start]) {
                    continue;
                }

                found.Clear();
                TryPush(true, start);
                while (stack.Count > 0) {
                    int cell = stack.Pop(), x = cell % Width;
                    found.Add(cell);
                    TryPush(x > 0, cell - 1);
                    TryPush(x < Width - 1, cell + 1);
                    TryPush(cell >= Width, cell - Width);
                    TryPush(cell < isOpen.Length - Width, cell + Width);
                }

                if (found.Count >= minCells) {
                    BlockField part = CreateEmpty();
                    found.ForEach(c => part.Cells[c] = true);
                    parts.Add(part);
                }
            }

            return parts;

            void TryPush(bool isValid, int cell) {
                if (isValid && isOpen[cell]) {
                    isOpen[cell] = false;
                    stack.Push(cell);
                }
            }
        }

        // Сколько занятых клеток левее и ниже: по этой таблице прямоугольник проверяется сразу целиком
        public int[] Sum() {
            int[] sums = new int[(Width + 1) * (Height + 1)];
            for (int y = 0; y < Height; y++) {
                for (int x = 0, row = 0; x < Width; x++) {
                    row += Cells[y * Width + x] ? 1 : 0;
                    sums[(y + 1) * (Width + 1) + x + 1] = sums[y * (Width + 1) + x + 1] + row;
                }
            }

            return sums;
        }

        public bool IsWhole(int[] sums, RectInt area) {
            int left = area.xMin - Min.x, bottom = area.yMin - Min.y, right = area.xMax - Min.x, top = area.yMax - Min.y, row = Width + 1;
            return left >= 0 && bottom >= 0 && right <= Width && top <= Height && sums[top * row + right] - sums[bottom * row + right] - sums[top * row + left] + sums[bottom * row + left] == area.width * area.height;
        }

        // Место под прямоугольник с наименьшей оценкой
        public RectInt? FindPlace(Vector2Int size, int step, Func<RectInt, float> getScore) {
            int[] sums = Sum();
            RectInt? best = null;
            float bestScore = float.MaxValue;
            for (int y = Min.y; y + size.y <= Min.y + Height; y += step) {
                for (int x = Min.x; x + size.x <= Min.x + Width; x += step) {
                    RectInt place = new(x, y, size.x, size.y);
                    if (IsWhole(sums, place) && getScore(place) is var score && score < bestScore) {
                        best = place;
                        bestScore = score;
                    }
                }
            }

            return best;
        }

        // Внешний край против часовой стрелки, без лесенок от клеток
        public List<Vector2> Trace(float tolerance) {
            int start = Array.IndexOf(Cells, true);
            if (start < 0) {
                return null;
            }

            // Идём по углам клеток, земля всегда слева
            Vector2Int[] ways = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
            Vector2Int first = Min + new Vector2Int(start % Width, start / Width), point = first;
            List<Vector2> points = new();
            int way = 0;
            do {
                points.Add(point);
                point += ways[way];
                way = new[] { way + 1, way, way + 3, way + 2 }.Select(w => w % 4).First(w => IsEdge(point, w));
            } while (point != first || way != 0);

            return Simplify(points, tolerance);

            bool IsEdge(Vector2Int corner, int direction) {
                (Vector2Int left, Vector2Int right) = direction switch {
                    0 => (corner, corner + Vector2Int.down),
                    1 => (corner + Vector2Int.left, corner),
                    2 => (corner - Vector2Int.one, corner + Vector2Int.left),
                    _ => (corner + Vector2Int.down, corner - Vector2Int.one)
                };
                return Has(left.x, left.y) && !Has(right.x, right.y);
            }
        }

        private static List<Vector2> Simplify(List<Vector2> points, float tolerance) {
            // Самые дальние друг от друга точки остаются при любом упрощении
            int from = 0, to = 0;
            for (int i = 0; i < 2; i++) {
                to = from;
                from = Enumerable.Range(0, points.Count).OrderByDescending(p => (points[p] - points[to]).sqrMagnitude).First();
            }

            (from, to) = (Mathf.Min(from, to), Mathf.Max(from, to));
            List<Vector2> result = new();
            Keep(points.GetRange(from, to - from + 1), result);
            Keep(points.Skip(to).Concat(points.Take(from + 1)).ToList(), result);
            return result;

            void Keep(List<Vector2> line, List<Vector2> kept) {
                Vector2 along = (line[^1] - line[0]).normalized;
                int farthest = 0;
                float distance = tolerance;
                for (int i = 1; i < line.Count - 1; i++) {
                    Vector2 offset = line[i] - line[0];
                    float aside = Mathf.Abs(offset.x * along.y - offset.y * along.x);
                    if (aside > distance) {
                        (farthest, distance) = (i, aside);
                    }
                }

                if (farthest == 0) {
                    kept.Add(line[0]);
                    return;
                }

                Keep(line.GetRange(0, farthest + 1), kept);
                Keep(line.GetRange(farthest, line.Count - farthest), kept);
            }
        }
    }
}
