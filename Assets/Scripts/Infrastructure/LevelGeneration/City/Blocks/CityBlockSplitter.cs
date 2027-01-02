using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Делит землю между большими улицами на кварталы. Каждая новая улица режет один кусок и упирается в соседние,
    // поэтому первые получаются длинными, а остальные кончаются на них буквой Т
    public class CityBlockSplitter {
        private const int Attempts = 14;
        private const float MinSide = 74f, MinPart = 0.5f, MaxAspect = 2.3f, MinLong = 1.3f;

        // Ближе друг к другу улицы в одну и ту же дорогу не упираются, а точно напротив могут
        private const float JunctionDistance = 42f, SameJunction = 2f;
        private const float SlantedChance = 0.45f;

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityDirections _directions;
        private readonly List<Vector2> _junctions = new();

        public CityBlockSplitter(Random random, CityPlan plan, CityDirections directions) {
            _random = random;
            _plan = plan;
            _directions = directions;
        }

        // isTaken забирает кусок целиком, например под парк. Остальные делятся до getTarget гектаров
        public List<BlockField> Split(CityRegion region, Func<float> getTarget, Func<BlockField, bool> isTaken, float maxAspect = MaxAspect) {
            List<BlockField> ready = new();
            Stack<BlockField> waiting = new(GetLand(region).FindParts(1000));
            while (waiting.Count > 0) {
                BlockField land = waiting.Pop();
                if (isTaken(land)) {
                    continue;
                }

                RectInt bounds = land.Bounds;
                float aspect = Mathf.Max(bounds.width, bounds.height) / (float)Mathf.Min(bounds.width, bounds.height);
                float hectares = GetHectares(land);
                bool isSmall = hectares < getTarget() && (aspect < maxAspect || hectares < MinLong);
                if (isSmall || ChooseCut(land, bounds) is not { } cut) {
                    ready.AddRange(CutTails(land));
                    continue;
                }

                AddStreet(cut);
                foreach (BlockField part in land.Select(i => land.Cells[i] && !HasStreet(land, i)).FindParts(600)) {
                    waiting.Push(part);
                }
            }

            return ready;
        }

        // Длинный язык земли между двумя улицами — не двор, а сквер сам по себе: иначе вместе с домами загружалась бы улица в полкилометра
        private static IEnumerable<BlockField> CutTails(BlockField land) {
            const int half = 12, minTail = 800, minLength = 60;
            BlockField body = land.Erode(half).Dilate(half);
            List<BlockField> tails = land.Select(i => land.Cells[i] && !body.Cells[i]).FindParts(minTail).Where(t => Mathf.Max(t.Bounds.width, t.Bounds.height) > minLength).ToList();
            List<BlockField> rest = tails.Count == 0 ? new List<BlockField> { land } : land.Select(i => land.Cells[i] && !tails.Any(t => t.Has(land.Min.x + i % land.Width, land.Min.y + i / land.Width))).FindParts(minTail);
            return rest.Count == 0 ? new[] { land } : rest.Concat(tails);
        }

        public static float GetHectares(BlockField land) => land.Count() / 10000f;

        private bool HasStreet(BlockField land, int cell) => _plan.Ground.Has(land.Min + new Vector2(cell % land.Width + 0.5f, cell / land.Width + 0.5f), GroundFlags.Street);

        private BlockField GetLand(CityRegion region) {
            const int edge = 4;
            Vector2Int min = Vector2Int.FloorToInt(region.Min) - Vector2Int.one * edge, max = Vector2Int.CeilToInt(region.Max) + Vector2Int.one * edge;
            BlockField land = new(min, max.x - min.x, max.y - min.y);
            return land.Select(i => {
                Vector2 point = min + new Vector2(i % land.Width + 0.5f, i / land.Width + 0.5f);
                return _plan.Ground.GetRegion(point) == region.Id && !_plan.Ground.Has(point, GroundFlags.Street);
            });
        }

        private List<Vector2> ChooseCut(BlockField land, RectInt bounds) {
            const float middle = 0.62f, longer = 1.25f, crowded = 60f, deadEnd = 90f, small = 200f;
            List<Vector2> best = null;
            float bestScore = float.MaxValue;
            bool isLong = bounds.width > bounds.height * longer || bounds.height > bounds.width * longer;
            for (int i = 0; i < Attempts; i++) {
                bool isAcross = isLong ? bounds.width > bounds.height : _random.Chance(0.5f);
                float part = _random.Range(1f - middle, middle);
                Vector2 start = isAcross ? new Vector2(bounds.xMin + bounds.width * part, 0f) : new Vector2(0f, bounds.yMin + bounds.height * part);
                // Точно напротив улицы с другой стороны
                if (_random.Chance(0.35f) && _junctions.Where(j => IsBeside(j)).ToList() is { Count: > 0 } near) {
                    start = _random.Pick(near);
                }

                if (FindStart(land, bounds, start, isAcross) is not { } inside) {
                    continue;
                }

                Vector2 direction = _random.Chance(SlantedChance) ? _directions.Get(inside, isAcross) : isAcross ? Vector2.up : Vector2.right;
                (Vector2 from, bool isFromJoined) = Trace(land, inside, -direction);
                (Vector2 to, bool isToJoined) = Trace(land, inside, direction);
                if (!isFromJoined && !isToJoined || Vector2.Distance(from, to) < MinSide * 0.8f || IsThroughPlot(from, to) || IsAlongStreet(from, to)) {
                    continue;
                }

                (float smaller, float larger) = GetParts(land, from, direction);
                float score = Mathf.Abs(larger - smaller) / (larger + smaller) * 30f + (isFromJoined ? 0f : deadEnd) + (isToJoined ? 0f : deadEnd) + (smaller < MinPart ? small : 0f) + _random.Range(0f, 25f);
                score += new[] { from, to }.Count(e => _junctions.Any(j => Vector2.Distance(j, e) is > SameJunction and < JunctionDistance)) * crowded;
                if (score < bestScore && smaller > MinPart * 0.6f) {
                    best = new List<Vector2> { from, to };
                    bestScore = score;
                }

                bool IsBeside(Vector2 j) => isAcross ? j.x > bounds.xMin + bounds.width * (1f - middle) && j.x < bounds.xMin + bounds.width * middle && j.y > bounds.yMin - 40 && j.y < bounds.yMax + 40
                    : j.y > bounds.yMin + bounds.height * (1f - middle) && j.y < bounds.yMin + bounds.height * middle && j.x > bounds.xMin - 40 && j.x < bounds.xMax + 40;
            }

            return best;
        }

        private bool IsThroughPlot(Vector2 from, Vector2 to) {
            const float half = 9f;
            Vector2 aside = Vector2.Perpendicular((to - from).normalized) * half;
            return new[] { Vector2.zero, aside, -aside }.Any(a => !_plan.Ground.IsFreeLine(from + a, to + a, GroundFlags.Reserved | GroundFlags.Building));
        }

        // Две улицы бок о бок не строят: между ними не встанет ни одного дома
        private bool IsAlongStreet(Vector2 from, Vector2 to) {
            const float step = 10f, atEnds = 20f, tooClose = 42f, parallel = 0.85f, maxBeside = 50f;
            Vector2 direction = (to - from).normalized;
            float length = Vector2.Distance(from, to), beside = 0f;
            for (float along = atEnds; along < length - atEnds; along += step) {
                Vector2 point = from + direction * along;
                if (_plan.Streets.Any(s => CityCurve.IsNear(s.Points, point, tooClose) && Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(s.Points, CityCurve.GetNearest(s.Points, point).along).direction, direction)) > parallel)) {
                    beside += step;
                }
            }

            return beside > maxBeside;
        }

        // Посередине самого длинного куска линии внутри земли
        private static Vector2? FindStart(BlockField land, RectInt bounds, Vector2 start, bool isAcross) {
            int from = isAcross ? bounds.yMin : bounds.xMin, to = isAcross ? bounds.yMax : bounds.xMax, length = 0, longest = 0, end = 0;
            for (int i = from; i <= to; i++) {
                length = isAcross ? land.Has((int)start.x, i) ? length + 1 : 0 : land.Has(i, (int)start.y) ? length + 1 : 0;
                if (length > longest) {
                    (longest, end) = (length, i);
                }
            }

            float middle = end - longest / 2f;
            return longest < 50 ? null : isAcross ? new Vector2(start.x, middle) : new Vector2(middle, start.y);
        }

        // До оси улицы, в которую упёрлись. Опушка и берег — тупик
        private (Vector2 point, bool isJoined) Trace(BlockField land, Vector2 start, Vector2 direction) {
            const float maxAhead = 30f, back = 5f;
            Vector2 point = start;
            while (land.Has(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))) {
                point += direction;
            }

            List<List<Vector2>> near = _plan.Streets.Select(s => s.Points).Where(p => CityCurve.IsNear(p, point, maxAhead)).ToList();
            float best = float.MaxValue;
            Vector2 joint = default;
            for (float along = 0f; along < maxAhead && near.Count > 0; along += 0.5f) {
                float distance = near.Min(n => CityCurve.GetNearest(n, point + direction * along).distance);
                if (distance < best) {
                    best = distance;
                    joint = point + direction * along;
                } else if (best < 1f) {
                    break;
                }
            }

            return best < 1f ? (joint, true) : (point - direction * back, false);
        }

        private static (float smaller, float larger) GetParts(BlockField land, Vector2 from, Vector2 direction) {
            const int step = 4;
            int left = 0, right = 0;
            for (int y = 0; y < land.Height; y += step) {
                for (int x = 0; x < land.Width; x += step) {
                    if (land.Cells[y * land.Width + x]) {
                        Vector2 offset = land.Min + new Vector2(x, y) - from;
                        bool isLeft = direction.x * offset.y - direction.y * offset.x > 0f;
                        left += isLeft ? 1 : 0;
                        right += isLeft ? 0 : 1;
                    }
                }
            }

            const float hectares = step * step / 10000f;
            return (Mathf.Min(left, right) * hectares, Mathf.Max(left, right) * hectares);
        }

        private void AddStreet(List<Vector2> ends) {
            const float step = 8f;
            int parts = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(ends[0], ends[1]) / step));
            CityStreet street = new() { Kind = StreetKind.Local, IsFixed = true, Points = Enumerable.Range(0, parts + 1).Select(i => Vector2.Lerp(ends[0], ends[1], i / (float)parts)).ToList() };
            _plan.Streets.Add(street);
            _plan.Ground.DrawLine(street.Points, street.Width, GroundFlags.Street);
            _junctions.AddRange(ends);
        }
    }
}
