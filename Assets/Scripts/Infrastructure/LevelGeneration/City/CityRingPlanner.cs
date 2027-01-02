using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // В городе дом можно объехать на машине: где вдоль стены нет ни улицы, ни проезда, ни соседнего дома, проезд прокладывают
    public class CityRingPlanner {
        private const GroundFlags Solid = GroundFlags.Building | GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Reserved;

        // От стены до середины проезда: отмостка, полоса газона и половина асфальта
        private const int Nearest = 6, Farthest = 14, Step = 2;
        private const int Half = 3;
        private const float ToWall = 4.9f, MaxExit = 75f;

        private readonly CityPlan _plan;
        private readonly CityRegion _region;
        private readonly CityRoadFinder _finder;

        // Земля, которую закрывает нарисованный на ней верх дома
        private List<RectInt> _covered;

        public CityRingPlanner(CityPlan plan, CityRegion region, CityRoadFinder finder) {
            _plan = plan;
            _region = region;
            _finder = finder;
        }

        public void AddAll() {
            List<CityBuilding> houses = _plan.Buildings.Where(b => CityCells.IsApartments(b) && _plan.Ground.GetRegion(b.Area.center) == _region.Id).OrderBy(b => b.Area.y).ThenBy(b => b.Area.x).ToList();
            _covered = houses.Select(h => new RectInt(h.Area.xMin - Half, h.Area.yMax, h.Area.width + 2 * Half, CityCells.GetOverhang(h.Storeys))).ToList();
            // Сначала там, где проезд сразу выйдет на дорогу с обеих сторон, потом с поворотом, и только потом тупики
            foreach (bool isThrough in new[] { true, false }) {
                foreach (CityBuilding house in houses) {
                    foreach (Side side in new[] { Side.South, Side.North, Side.West, Side.East }) {
                        if (!IsServed(house, side)) {
                            TryAdd(house, side, isThrough);
                        }
                    }
                }
            }
        }

        // Верх дома нарисован на земле за ним, поэтому задняя сторона начинается там, где кончается рисунок
        private static RectInt GetDrawn(CityBuilding house) => new(house.Area.position, house.Area.size + Vector2Int.up * CityCells.GetOverhang(house.Storeys));

        // Вдоль стены уже ездят или там вплотную стоит сосед
        private bool IsServed(CityBuilding house, Side side) {
            const int toRoad = 16, toNeighbour = 10, near = 2, step = 5;
            const float enough = 0.7f;
            (Vector2 from, Vector2 to, Vector2 outside) = GetWall(house, side);
            int count = Mathf.Max(2, Mathf.RoundToInt((to - from).magnitude / step)), served = 0;
            for (int i = 0; i < count; i++) {
                Vector2 point = Vector2.Lerp(from, to, (i + 0.5f) / count);
                for (int away = near; away <= toRoad; away++) {
                    bool isStreet = _plan.Ground.Has(point + outside * away, GroundFlags.Street), isSolid = _plan.Ground.Has(point + outside * away, Solid);
                    if (isStreet || isSolid) {
                        served += isStreet || away <= toNeighbour ? 1 : 0;
                        break;
                    }
                }
            }

            return served >= count * enough;
        }

        private static (Vector2 from, Vector2 to, Vector2 outside) GetWall(CityBuilding house, Side side) {
            RectInt area = house.Area, drawn = GetDrawn(house);
            return side switch {
                Side.South => (new Vector2(area.xMin, area.yMin), new Vector2(area.xMax, area.yMin), Vector2.down),
                Side.North => (new Vector2(area.xMin, drawn.yMax), new Vector2(area.xMax, drawn.yMax), Vector2.up),
                Side.West => (new Vector2(area.xMin, area.yMin), new Vector2(area.xMin, area.yMax), Vector2.left),
                _ => (new Vector2(area.xMax, area.yMin), new Vector2(area.xMax, area.yMax), Vector2.right)
            };
        }

        private void TryAdd(CityBuilding house, Side side, bool isThrough) {
            (Vector2 from, Vector2 to, Vector2 outside) = GetWall(house, side);
            Vector2 along = (to - from).normalized;
            // К подъездам подъезжают в любом случае
            bool isAtDoors = CityCells.IsEndOn(house) ? house.Yard == side : side == Side.South;
            List<Vector2> best = null;
            float bestScore = float.MaxValue;
            // За домом места до стены достаточно уже у края рисунка
            for (int away = side == Side.North ? Step : Nearest; away <= Farthest; away += Step) {
                Vector2 first = from + outside * away, last = to + outside * away;
                if (!_finder.IsPassable(first, last, ToWall) || IsCovered(first, last)) {
                    continue;
                }

                List<Vector2> own = new() { first, last };
                List<Vector2> back = FindEnd(first, -along, outside, own, isThrough), ahead = FindEnd(last, along, outside, own, isThrough);
                if (back == null && ahead == null || isThrough && (back == null || ahead == null)) {
                    continue;
                }

                const float deadEnd = 80f;
                List<Vector2> points = Enumerable.Reverse(back ?? new List<Vector2>()).Concat(own).Concat(ahead ?? new List<Vector2>()).ToList();
                float score = CityCurve.GetLength(points) + away * 2f + (back == null || ahead == null ? deadEnd : 0f);
                if (score < bestScore && (isAtDoors || !IsDoubled(points))) {
                    (best, bestScore) = (points, score);
                }
            }

            if (best != null) {
                _finder.AddDrive(Round(best));
            }
        }

        // Две дороги бок о бок с полоской травы между ними
        private bool IsDoubled(List<Vector2> points) {
            const float toEnd = 9f, aside = 10f, parallel = 0.9f, most = 0.12f, step = 2f;
            CityWalk walk = new(points);
            int count = 0, doubled = 0;
            List<List<Vector2>> near = new();
            for (float along = toEnd; along < walk.Length - toEnd; along += step, count++) {
                (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                _finder.All.Find(point, aside, null, near);
                doubled += near.Any(r => Mathf.Abs(Vector2.Dot(CityCurve.GetPoint(r, CityCurve.GetNearest(r, point).along).direction, direction)) > parallel) ? 1 : 0;
            }

            return doubled > count * most;
        }

        // Прямо до дороги, а если не выйти, то за угол дома
        private List<Vector2> FindEnd(Vector2 end, Vector2 along, Vector2 outside, List<Vector2> own, bool isStraight) {
            const int minTurn = 6, maxTurn = 18, step = 4;
            if (_finder.FindRoad(end, along, own, MaxExit, null, ToWall) is { } found && IsGoodExit(found) && !IsCovered(end, found)) {
                return new List<Vector2> { found };
            }

            if (isStraight) {
                return null;
            }

            for (int ahead = minTurn; ahead <= maxTurn; ahead += step) {
                Vector2 corner = end + along * ahead;
                if (!_finder.IsPassable(end, corner, ToWall) || IsCovered(end, corner)) {
                    return null;
                }

                foreach (Vector2 turn in new[] { -outside, outside }) {
                    if (_finder.FindRoad(corner, turn, own, MaxExit, null, ToWall) is { } exit && IsGoodExit(exit) && !IsCovered(corner, exit)) {
                        return new List<Vector2> { corner, exit };
                    }
                }
            }

            return null;
        }

        // Проезд уходил бы под крышу чужого дома, как в тоннель
        private bool IsCovered(Vector2 from, Vector2 to) {
            const int most = 2;
            return Enumerable.Range(0, Mathf.CeilToInt((to - from).magnitude)).Select(i => Vector2Int.FloorToInt(Vector2.MoveTowards(from, to, i))).Count(c => _covered.Any(r => r.Contains(c))) > most;
        }

        // С улицы на улицу у самого перекрёстка не сворачивают, а проезды сходятся как угодно
        private bool IsGoodExit(Vector2 exit) => !_plan.Streets.Any(s => CityCurve.IsNear(s.Points, exit, 1.5f)) || !_finder.All.IsNearJunction(exit);

        // Поворот по дуге, а не углом
        private static List<Vector2> Round(List<Vector2> points) {
            const float radius = 3.5f, straight = 0.99f;
            const int parts = 6;
            List<Vector2> result = new() { points[0] };
            for (int i = 1; i < points.Count - 1; i++) {
                Vector2 before = (points[i] - points[i - 1]).normalized, after = (points[i + 1] - points[i]).normalized;
                if (Vector2.Dot(before, after) > straight) {
                    continue;
                }

                float cut = Mathf.Min(radius, Vector2.Distance(points[i - 1], points[i]) / 2f, Vector2.Distance(points[i], points[i + 1]) / 2f);
                result.AddRange(CityCurve.Bend(points[i] - before * cut, points[i], points[i] + after * cut).Where((_, index) => index % (16 / parts) == 0));
            }

            result.Add(points[^1]);
            return result;
        }
    }
}
