using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Что в подвале уже занято: трубы, проёмы, марш, оборудование. По нему трубы расходятся, не задевая друг друга
    public class BasementSpace {
        // Чего стоит столкнуться, лечь на экране поверх чужой трубы вдоль неё и пересечь её на экране
        public const float HitCost = 1000f;
        private const float HideCost = 12f, CrossCost = 0.5f;

        private readonly List<Piece> _pieces = new();

        // У дома торцом «вдоль» на экране — вверх
        private readonly bool _isUpright;

        private readonly struct Piece {
            public readonly Vector3 Min, Max;
            public readonly Vector2 ScreenMin, ScreenMax;
            public readonly bool IsLying;

            // null — не труба
            public readonly BasementPipe Pipe;

            public Piece(Vector3 from, Vector3 to, float radius, bool isUpright, BasementPipe pipe) {
                Min = Vector3.Min(from, to) - Vector3.one * radius;
                Max = Vector3.Max(from, to) + Vector3.one * radius;
                Vector2 start = GetScreen(from, isUpright), end = GetScreen(to, isUpright);
                ScreenMin = Vector2.Min(start, end) - Vector2.one * radius;
                ScreenMax = Vector2.Max(start, end) + Vector2.one * radius;
                IsLying = start.y == end.y;
                Pipe = pipe;
            }

            public bool Hits(in Piece other) => Min.x < other.Max.x && Max.x > other.Min.x && Min.y < other.Max.y && Max.y > other.Min.y && Min.z < other.Max.z && Max.z > other.Min.z;

            // Две ветки подошли к одной точке с разных сторон: это крестовина, а не столкновение
            public static bool Meet(BasementPipe a, IReadOnlyList<Vector3> way, BasementPipe b) {
                const float near = 0.01f;
                return b != null && a.Kind == b.Kind && a.IsReturn == b.IsReturn && b.Way != null && b.End == PipeEnd.Joint && a.End == PipeEnd.Joint && (way[^1] - b.Way[^1]).sqrMagnitude < near * near;
            }

            public bool Hides(in Piece other) => ScreenMin.x < other.ScreenMax.x && ScreenMax.x > other.ScreenMin.x && ScreenMin.y < other.ScreenMax.y && ScreenMax.y > other.ScreenMin.y;

            private static Vector2 GetScreen(Vector3 point, bool isUpright) => isUpright ? new Vector2(point.y, point.x + point.z) : new Vector2(point.x, point.y + point.z);
        }

        public BasementSpace(bool isUpright) {
            _isUpright = isUpright;
        }

        // Половина нарисованной толщины в клетках
        public static float GetRadius(NetworkKind kind, PipeThickness thickness) {
            bool isCable = kind is NetworkKind.LowVoltage or NetworkKind.Telecom, isWater = kind is NetworkKind.ColdWater or NetworkKind.HotWater;
            return thickness switch {
                PipeThickness.Cable => 2f,
                PipeThickness.Thin => 2.5f,
                _ => isCable ? 5f : isWater ? 3.5f : thickness == PipeThickness.Middle ? 4f : kind == NetworkKind.Sewer ? 5f : 6f
            } / 32f;
        }

        public void AddObstacle(Vector3 min, Vector3 max) => _pieces.Add(new Piece(min, max, 0f, _isUpright, null));

        public void Add(BasementPipe pipe, IReadOnlyList<Vector3> way) {
            for (int i = 1; i < way.Count; i++) {
                _pieces.Add(new Piece(way[i - 1], way[i], GetRadius(pipe.Kind, pipe.Thickness), _isUpright, pipe));
            }
        }

        // Место магистрали занимали с запасом, а легла она короче
        public void Remove(BasementPipe pipe) => _pieces.RemoveAll(p => p.Pipe == pipe);

        // Какие трубы он задевает. Проём или оборудование — null
        public List<BasementPipe> GetHits(BasementPipe pipe, IReadOnlyList<Vector3> way, params BasementPipe[] joined) {
            List<BasementPipe> hits = new();
            for (int i = 1; i < way.Count; i++) {
                Piece piece = new(way[i - 1], way[i], GetRadius(pipe.Kind, pipe.Thickness), _isUpright, pipe);
                hits.AddRange(_pieces.Where(p => p.Pipe != pipe && (p.Pipe == null || !joined.Contains(p.Pipe)) && piece.Hits(p) && !Piece.Meet(pipe, way, p.Pipe)).Select(p => p.Pipe));
            }

            return hits.Distinct().ToList();
        }

        // Чем путь плох, кроме длины. target и source — трубы, к которым он подключается. Дороже limit не считает
        public float GetCost(BasementPipe pipe, IReadOnlyList<Vector3> way, BasementPipe target, BasementPipe source, float limit) {
            float cost = 0f;
            for (int i = 1; i < way.Count; i++) {
                Piece piece = new(way[i - 1], way[i], GetRadius(pipe.Kind, pipe.Thickness), _isUpright, pipe);
                foreach (Piece other in _pieces) {
                    bool isHit = piece.Hits(other);
                    if (!isHit && (other.Pipe == null || !piece.Hides(other)) || other.Pipe == pipe) {
                        continue;
                    }

                    if (other.Pipe != null && (other.Pipe == target || other.Pipe == source || isHit && Piece.Meet(pipe, way, other.Pipe))) {
                        continue;
                    }

                    cost += isHit ? HitCost : piece.IsLying == other.IsLying ? HideCost : CrossCost;
                    if (cost >= limit) {
                        return cost;
                    }
                }
            }

            return cost;
        }
    }
}
