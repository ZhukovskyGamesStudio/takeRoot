using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Пути, которыми может пройти одна труба. Их сотни на каждую, поэтому точки лежат подряд в одном массиве, а не в своём у каждого
    public class BasementWays {
        // Во сколько клеток пути обходится лишний поворот
        private const float CornerCost = 1.5f;

        private readonly List<Way> _all = new();
        private readonly Vector2Int _size;
        private Vector3[] _points = new Vector3[1024];
        private int _count;

        // Длина и номер пути в одном числе: сортировать числа быстрее, а равные остаются по порядку
        private ulong[] _order = new ulong[256];

        // Точка в стене, откуда труба выходит к началу пути
        private Vector3? _wall;
        private float _limit;
        private bool _hasInside, _isStartFromAbove, _isEndFromAbove;

        public readonly struct Way {
            public readonly int From, Count;
            public readonly float Length;
            public readonly BasementPipe Target;
            public readonly bool IsInside;

            public Way(int from, int count, float length, BasementPipe target, bool isInside) {
                From = from;
                Count = count;
                Length = length;
                Target = target;
                IsInside = isInside;
            }
        }

        public BasementWays(Vector2Int size) {
            _size = size;
        }

        // Новая труба: пути внутри дома ещё не встречались
        public void Start() => _hasInside = false;

        // Пути не короче limit уже не нужны
        public void Clear(float limit) {
            _all.Clear();
            _count = 0;
            _limit = limit;
            SetEnds(null, false, false);
        }

        // Для путей, которые добавят дальше: стена, откуда они начинаются, и концы, к которым можно подойти только сверху
        public void SetEnds(Vector3? wall, bool isStartFromAbove, bool isEndFromAbove) {
            _wall = wall;
            _isStartFromAbove = isStartFromAbove;
            _isEndFromAbove = isEndFromAbove;
        }

        // joint — точка на трубе, к которой путь подходит последним куском
        public void Add(BasementPipe target, ReadOnlySpan<Vector3> points, Vector3? joint = null) {
            int from = _count, start = _wall.HasValue ? from + 1 : from;
            while (start + points.Length + 1 > _points.Length) {
                Array.Resize(ref _points, _points.Length * 2);
            }

            points.CopyTo(_points.AsSpan(start));
            int count = Clean(_points.AsSpan(start, points.Length));
            if (joint is { } last) {
                _points[start + count] = last;
                count = Clean(_points.AsSpan(start, count + 1));
            }

            if (_isStartFromAbove && !IsFromAbove(_points[start], _points[start + 1]) || _isEndFromAbove && !IsFromAbove(_points[start + count - 1], _points[start + count - 2])) {
                return;
            }

            if (_wall is { } wall) {
                _points[from] = wall;
                count = Clean(_points.AsSpan(from, count + 1));
            }

            ReadOnlySpan<Vector3> way = _points.AsSpan(from, count);
            bool isInside = IsInside(way);
            _hasInside |= isInside;
            float length = GetLength(way);
            if (length < _limit) {
                _all.Add(new Way(from, count, length, target, isInside));
                _count += count;
            }
        }

        // От коротких к длинным. Некуда деться — лучше труба за краем, чем дом без трубы
        public int Sort() {
            if (_hasInside) {
                _all.RemoveAll(w => !w.IsInside);
            }

            if (_order.Length < _all.Count) {
                _order = new ulong[_all.Count * 2];
            }

            for (int i = 0; i < _all.Count; i++) {
                _order[i] = (ulong)(uint)BitConverter.SingleToInt32Bits(_all[i].Length) << 32 | (uint)i;
            }

            Array.Sort(_order, 0, _all.Count);
            return _all.Count;
        }

        // Который по длине
        public Way Get(int place) => _all[(int)(uint)_order[place]];

        public ReadOnlySpan<Vector3> GetPoints(in Way way) => _points.AsSpan(way.From, way.Count);

        // Где вдоль дома лежат все пути
        public (float From, float To) GetSpan() {
            float from = float.MaxValue, to = float.MinValue;
            foreach (Way way in _all) {
                foreach (Vector3 point in GetPoints(way)) {
                    from = Mathf.Min(from, point.x);
                    to = Mathf.Max(to, point.x);
                }
            }

            return (from, to);
        }

        public static float GetLength(ReadOnlySpan<Vector3> way) {
            float length = (way.Length - 2) * CornerCost;
            for (int i = 1; i < way.Length; i++) {
                length += (way[i] - way[i - 1]).magnitude;
            }

            return length;
        }

        // Убирает точки, в которых труба не поворачивает. Возвращает, сколько осталось
        public static int Clean(Span<Vector3> points) {
            int count = 0;
            foreach (Vector3 point in points) {
                if (count > 0 && points[count - 1] == point) {
                    continue;
                }

                if (count > 1 && IsStraight(points[count - 2], points[count - 1], point)) {
                    count--;
                }

                points[count++] = point;
            }

            return count;
        }

        public static bool IsInside(Vector3 point, Vector2Int size) {
            const float gap = 0.5f;
            return point.x > -gap && point.y > -gap && point.x < size.x - 1f + gap && point.y < size.y - 1f + gap;
        }

        private bool IsInside(ReadOnlySpan<Vector3> way) {
            foreach (Vector3 point in way) {
                if (!IsInside(point, _size)) {
                    return false;
                }
            }

            return true;
        }

        // В шкаф под потолком кабель спускается сверху, а не заходит петлёй снизу
        private static bool IsFromAbove(Vector3 flange, Vector3 turn) => flange.z < BasementRouter.LowestAbove || turn.z >= flange.z;

        private static bool IsStraight(Vector3 a, Vector3 b, Vector3 c) => a.x == b.x && b.x == c.x && a.y == b.y && b.y == c.y || a.x == b.x && b.x == c.x && a.z == b.z && b.z == c.z || a.y == b.y && b.y == c.y && a.z == b.z && b.z == c.z;
    }
}
