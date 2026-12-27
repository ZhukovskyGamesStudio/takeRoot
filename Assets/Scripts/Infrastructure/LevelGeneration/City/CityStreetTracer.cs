using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Прокладывает улицы по направлениям местности. Большие ищут переезд или мост, маленькие заканчиваются внутри своего куска
    public class CityStreetTracer {
        private const float Step = 8f;
        private const float DistrictSpacing = 540f, CrossingDistance = 420f, MaxCrossing = 330f, MaxMainCrossing = 1500f;
        private const int MaxLevelCrossings = 6, MaxBridges = 3;

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityDirections _directions;
        // Между дворами улицы идут ровно по сторонам карты, как стоят дома
        private bool _isStraight;
        private readonly List<Vector2> _levelCrossings = new(), _bridges = new();

        public CityStreetTracer(Random random, CityPlan plan, CityDirections directions) {
            _random = random;
            _plan = plan;
            _directions = directions;
        }

        public void AddMainStreets() {
            foreach (bool isAcross in new[] { false, true }) {
                List<Vector2> points = TraceBig(_plan.Center, isAcross, true, _ => true, null);
                AddStreet(points, StreetKind.Main);
            }
        }

        public void AddDistrictStreets(System.Func<Vector2, bool> isInTown) {
            foreach (bool isAcross in new[] { false, true }) {
                PointIndex index = new(80f);
                index.Add(_plan.Streets[isAcross ? 1 : 0].Points);
                Queue<List<Vector2>> queue = new();
                queue.Enqueue(_plan.Streets[isAcross ? 1 : 0].Points);
                List<List<Vector2>> found = new();
                while (queue.Count > 0) {
                    List<Vector2> line = queue.Dequeue();
                    for (float along = 0f; along < CityCurve.GetLength(line); along += 160f) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(line, along);
                        foreach (int side in new[] { -1, 1 }) {
                            Vector2 seed = point + Vector2.Perpendicular(direction) * side * DistrictSpacing * _random.Range(0.72f, 1.2f);
                            if (!isInTown(seed) || _plan.Ground.Has(seed, GroundFlags.Shore | GroundFlags.Water | GroundFlags.Track) || index.IsNear(seed, DistrictSpacing * 0.7f)) {
                                continue;
                            }

                            List<Vector2> street = TraceBig(seed, isAcross, false, isInTown, index);
                            if (CityCurve.GetLength(street) < 260f) {
                                continue;
                            }

                            index.Add(street);
                            queue.Enqueue(street);
                            found.Add(street);
                        }
                    }
                }

                found.ForEach(s => AddStreet(s, StreetKind.District));
            }
        }

        private List<Vector2> TraceBig(Vector2 start, bool isAcross, bool isMain, System.Func<Vector2, bool> isInTown, PointIndex others) {
            List<Vector2> back = TraceBigHalf(start, isAcross, -1f, isMain, isInTown, others);
            back.Reverse();
            back.AddRange(TraceBigHalf(start, isAcross, 1f, isMain, isInTown, others).Skip(1));
            return back;
        }

        private List<Vector2> TraceBigHalf(Vector2 start, bool isAcross, float sign, bool isMain, System.Func<Vector2, bool> isInTown, PointIndex others) {
            const GroundFlags barriers = GroundFlags.Water | GroundFlags.Track;
            List<Vector2> points = new() { start };
            while (true) {
                Vector2 point = points[^1], direction = _directions.Get(point, isAcross) * sign, next = point + direction * Step;
                if (!_plan.Ground.Contains(next)) {
                    return points;
                }

                if (!isMain && (!isInTown(next) || others.IsNear(next, DistrictSpacing * 0.45f))) {
                    return points;
                }

                if (!_plan.Ground.Has(next, barriers)) {
                    points.Add(next);
                    continue;
                }

                // Через воду и пути — напрямик, до другого края
                bool isTrack = _plan.Ground.Has(next, GroundFlags.Track);
                Vector2 end = next;
                float length = 0f, max = isMain ? MaxMainCrossing : MaxCrossing;
                while (_plan.Ground.Has(end, barriers) && _plan.Ground.Contains(end) && length < max) {
                    end += direction * Step;
                    length += Step;
                }

                if (!_plan.Ground.Contains(end)) {
                    return points;
                }

                List<Vector2> crossings = isTrack ? _levelCrossings : _bridges;
                bool isAllowed = isMain || length < max && crossings.Count < (isTrack ? MaxLevelCrossings : MaxBridges) && crossings.All(c => Vector2.Distance(c, next) > CrossingDistance);
                if (!isAllowed) {
                    // Тупик у насыпи или у воды никому не нужен: улица кончается чуть раньше
                    int extra = Mathf.Min(3, points.Count - 1);
                    points.RemoveRange(points.Count - extra, extra);
                    return points;
                }

                crossings.Add((next + end) / 2f);
                points.Add(end);
            }
        }

        // Параллельные улицы куска города, потом переулки между ними вразбежку
        public List<CityStreet> AddLocalStreets(CityRegion region, float spacing, Vector2 lanesDistance, StreetKind kind, bool isAcross, bool isStraight = false) {
            _isStraight = isStraight;
            PointIndex index = new(40f);
            List<CityStreet> streets = AddAroundPlots(region, kind);
            streets.ForEach(s => index.Add(s.Points));
            List<List<Vector2>> rows = CreateRows(region, spacing, isAcross, index);
            streets.AddRange(rows.Select(r => AddStreet(r, kind)));
            PointIndex lanes = new(40f);
            foreach (List<Vector2> row in rows) {
                foreach (int side in _random.Chance(0.5f) ? new[] { 1, -1 } : new[] { -1, 1 }) {
                    float length = CityCurve.GetLength(row);
                    for (float along = _random.Range(lanesDistance.x * 0.4f, lanesDistance.y * 0.6f); along < length - 40f; along += _random.Range(lanesDistance.x, lanesDistance.y)) {
                        Vector2 start = CityCurve.GetPoint(row, along).point;
                        // Переулок часто идёт дальше через следующую улицу
                        for (int i = 0; i < 6 && !lanes.IsNear(start, lanesDistance.x * 0.6f); i++) {
                            List<Vector2> lane = TraceLane(start, region, !isAcross, side, spacing * 2.4f);
                            if (lane == null) {
                                break;
                            }

                            lanes.Add(lane);
                            streets.Add(AddStreet(lane, kind));
                            start = lane[^1];
                            if (_random.Chance(0.45f)) {
                                break;
                            }
                        }
                    }
                }
            }

            _isStraight = false;
            return streets;
        }

        private Vector2 GetDirection(Vector2 point, bool isAcross) => _isStraight ? isAcross ? Vector2.up : Vector2.right : _directions.Get(point, isAcross);

        // Парк, больница и школа в частном секторе обойдены улицей: соседние упираются в неё, а не в забор
        private List<CityStreet> AddAroundPlots(CityRegion region, StreetKind kind) {
            const float minLength = 50f, toStreet = 34f;
            float aside = kind == StreetKind.Local ? 9f : 6f;
            List<CityStreet> streets = new();
            foreach (RectInt plot in _plan.Plots.Where(p => _plan.Ground.GetRegion(p.center) == region.Id).ToList()) {
                List<Vector2> around = GetRing(plot, aside);
                // Где рядом уже идёт улица, вторая не нужна
                List<bool> isNeeded = around.Select(p => IsInside(p, region) && !_plan.Streets.Any(s => CityCurve.IsNear(s.Points, p, toStreet))).ToList();
                int gap = isNeeded.IndexOf(false);
                if (gap < 0) {
                    streets.Add(AddStreet(around.Append(around[0]).ToList(), kind));
                    continue;
                }

                List<Vector2> run = new();
                for (int i = 1; i <= around.Count; i++) {
                    int index = (gap + i) % around.Count;
                    if (isNeeded[index]) {
                        run.Add(around[index]);
                        continue;
                    }

                    if (CityCurve.GetLength(run) > minLength) {
                        JoinStreet(run, toStreet * 1.5f);
                        run.Reverse();
                        JoinStreet(run, toStreet * 1.5f);
                        streets.Add(AddStreet(run, kind));
                    }

                    run = new List<Vector2>();
                }
            }

            return streets;
        }

        private static List<Vector2> GetRing(RectInt plot, float aside) {
            Vector2 min = plot.min - Vector2.one * aside, max = plot.max + Vector2.one * aside;
            Vector2[] corners = { min, new(max.x, min.y), max, new(min.x, max.y) };
            return Enumerable.Range(0, 4).SelectMany(i => {
                Vector2 from = corners[i], to = corners[(i + 1) % 4];
                int parts = Mathf.CeilToInt(Vector2.Distance(from, to) / Step);
                return Enumerable.Range(0, parts).Select(j => Vector2.Lerp(from, to, j / (float)parts));
            }).ToList();
        }

        private void JoinStreet(List<Vector2> points, float reach) {
            Vector2 end = points[^1];
            (float distance, Vector2 point) = _plan.Streets.Select(s => (s.Points, nearest: CityCurve.GetNearest(s.Points, end))).Select(s => (s.nearest.distance, CityCurve.GetPoint(s.Points, s.nearest.along).point)).OrderBy(s => s.distance).First();
            if (distance < reach && !IsThroughReserved(end, point) && _plan.Ground.IsFreeLine(end, point, GroundFlags.Water | GroundFlags.Track)) {
                points.Add(point);
            }
        }

        private List<List<Vector2>> CreateRows(CityRegion region, float spacing, bool isAcross, PointIndex index) {
            List<List<Vector2>> rows = new();
            Queue<Vector2> seeds = new();
            seeds.Enqueue(region.Center);
            // Кусок может быть кривым, а до его углов соседние ряды не доведут
            for (int i = 0; i < 40; i++) {
                seeds.Enqueue(new Vector2(_random.Range(region.Min.x, region.Max.x), _random.Range(region.Min.y, region.Max.y)));
            }

            Stack<Vector2> neighbours = new();
            while (seeds.Count > 0 || neighbours.Count > 0) {
                Vector2 seed = neighbours.Count > 0 ? neighbours.Pop() : seeds.Dequeue();
                Vector2 side = GetDirection(seed, !isAcross) * spacing * 0.42f;
                if (!IsInside(seed, region) || !IsInside(seed + side, region) || !IsInside(seed - side, region) || index.IsNear(seed, spacing * 0.88f)) {
                    continue;
                }

                List<Vector2> row = TraceRow(seed, region, isAcross, -1f, spacing, index);
                row.Reverse();
                row.AddRange(TraceRow(seed, region, isAcross, 1f, spacing, index).Skip(1));
                if (CityCurve.GetLength(row) < 90f) {
                    continue;
                }

                index.Add(row);
                rows.Add(row);
                for (int i = 0; i < row.Count; i += 8) {
                    Vector2 normal = GetDirection(row[i], !isAcross) * spacing * _random.Range(0.95f, 1.08f);
                    neighbours.Push(row[i] + normal);
                    neighbours.Push(row[i] - normal);
                }
            }

            return rows;
        }

        private List<Vector2> TraceRow(Vector2 start, CityRegion region, bool isAcross, float sign, float spacing, PointIndex others) {
            List<Vector2> points = new() { start };
            while (true) {
                Vector2 point = points[^1], direction = GetDirection(point, isAcross) * sign, next = point + direction * Step;
                bool isNearOther = others.TryGetNear(next, spacing * 0.5f, out Vector2 near);
                if (IsThroughReserved(point, isNearOther ? near : next)) {
                    return points;
                }

                if (isNearOther) {
                    points.Add(near);
                    return points;
                }

                if (IsInside(next, region)) {
                    points.Add(next);
                    continue;
                }

                // Вышли к большой улице — дотягиваем до её середины, иначе это тупик
                for (float ahead = Step; ahead <= Step * 3f; ahead += 2f) {
                    if (_plan.Ground.Has(point + direction * ahead, GroundFlags.Street)) {
                        points.Add(point + direction * (ahead + Step));
                        return points;
                    }
                }

                if (points.Count > 2) {
                    points.RemoveAt(points.Count - 1);
                }

                return points;
            }
        }

        private List<Vector2> TraceLane(Vector2 start, CityRegion region, bool isAcross, float sign, float maxLength) {
            const float ownStreet = 18f, joint = 6f;
            List<Vector2> points = new() { start };
            for (float length = Step; length < maxLength; length += Step) {
                Vector2 direction = GetDirection(points[^1], isAcross) * sign, next = points[^1] + direction * Step;
                Vector2 side = Vector2.Perpendicular(direction) * ownStreet / 2f;
                if (_plan.Ground.Has(next, GroundFlags.Reserved) || _plan.Ground.Has(next + side, GroundFlags.Reserved) || _plan.Ground.Has(next - side, GroundFlags.Reserved)) {
                    return null;
                }

                if (length > ownStreet && _plan.Ground.Has(next, GroundFlags.Street)) {
                    points.Add(next + direction * joint);
                    return length > 40f ? points : null;
                }

                if (length > ownStreet && !IsInside(next, region)) {
                    return null;
                }

                points.Add(next);
            }

            return null;
        }

        // Участок школы улица обходит с запасом на свою ширину
        private bool IsThroughReserved(Vector2 from, Vector2 to) {
            const float step = 3f, ownStreet = 14f;
            Vector2 direction = (to - from).normalized, side = Vector2.Perpendicular(direction) * ownStreet / 2f;
            for (float along = 0f; along < Vector2.Distance(from, to); along += step) {
                Vector2 point = from + direction * along;
                if (_plan.Ground.Has(point, GroundFlags.Reserved) || _plan.Ground.Has(point + side, GroundFlags.Reserved) || _plan.Ground.Has(point - side, GroundFlags.Reserved)) {
                    return true;
                }
            }

            return false;
        }

        private bool IsInside(Vector2 point, CityRegion region) => _plan.Ground.GetRegion(point) == region.Id && !_plan.Ground.Has(point, GroundFlags.Reserved | GroundFlags.Track);

        private CityStreet AddStreet(List<Vector2> points, StreetKind kind) {
            CutTail(points);
            points.Reverse();
            CutTail(points);
            points.Reverse();
            CityStreet street = new() { Points = points, Kind = kind };
            _plan.Streets.Add(street);
            _plan.Ground.DrawLine(points, street.Width, GroundFlags.Street);
            return street;
        }

        // На перекрёстке улица кончается посередине поперечной и не торчит за неё коротким хвостом
        private void CutTail(List<Vector2> points) {
            const float maxTail = 20f, reach = 40f;
            Vector2 end = points[^1];
            List<(Vector2 from, Vector2 to)> near = new();
            foreach (List<Vector2> other in _plan.Streets.Select(s => s.Points)) {
                for (int i = 1; i < other.Count; i++) {
                    // Через воду и пути отрезок длинный, его концы могут быть далеко
                    if ((other[i] - end).sqrMagnitude < reach * reach || Vector2.Distance(other[i], other[i - 1]) > reach / 2f) {
                        near.Add((other[i - 1], other[i]));
                    }
                }
            }

            (int index, Vector2 point)? cut = null;
            float tail = 0f;
            for (int i = points.Count - 1; i > 0 && tail < maxTail; i--) {
                foreach ((Vector2 from, Vector2 to) in near) {
                    if (TryCross(points[i - 1], points[i], from, to, out Vector2 cross) && tail + Vector2.Distance(cross, points[i]) < maxTail && (cut?.index != i || Vector2.Distance(cross, points[i - 1]) < Vector2.Distance(cut.Value.point, points[i - 1]))) {
                        cut = (i, cross);
                    }
                }

                tail += Vector2.Distance(points[i - 1], points[i]);
            }

            if (cut is not { } found || found.index == 1 && Vector2.Distance(found.point, points[0]) < 1f) {
                return;
            }

            points.RemoveRange(found.index, points.Count - found.index);
            points.Add(found.point);
        }

        private static bool TryCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 cross) {
            Vector2 first = b - a, second = d - c;
            float area = first.x * second.y - first.y * second.x;
            cross = default;
            if (Mathf.Abs(area) < 0.001f) {
                return false;
            }

            Vector2 offset = c - a;
            float t = (offset.x * second.y - offset.y * second.x) / area, u = (offset.x * first.y - offset.y * first.x) / area;
            cross = a + first * t;
            return t is >= 0f and <= 1f && u is >= 0f and <= 1f;
        }

        // Точки линий, разложенные по клеткам, чтобы быстро искать соседнюю улицу
        private class PointIndex {
            private readonly Dictionary<Vector2Int, List<Vector2>> _cells = new();
            private readonly float _size;

            public PointIndex(float size) {
                _size = size;
            }

            public void Add(IEnumerable<Vector2> points) {
                foreach (Vector2 point in points) {
                    Vector2Int cell = Vector2Int.FloorToInt(point / _size);
                    if (!_cells.TryGetValue(cell, out List<Vector2> list)) {
                        _cells[cell] = list = new List<Vector2>();
                    }

                    list.Add(point);
                }
            }

            public bool IsNear(Vector2 point, float distance) => TryGetNear(point, distance, out _);

            public bool TryGetNear(Vector2 point, float distance, out Vector2 near) {
                near = default;
                float best = distance;
                Vector2Int cell = Vector2Int.FloorToInt(point / _size);
                int reach = Mathf.CeilToInt(distance / _size);
                for (int x = -reach; x <= reach; x++) {
                    for (int y = -reach; y <= reach; y++) {
                        if (!_cells.TryGetValue(cell + new Vector2Int(x, y), out List<Vector2> list)) {
                            continue;
                        }

                        foreach (Vector2 other in list) {
                            float current = Vector2.Distance(other, point);
                            if (current < best) {
                                best = current;
                                near = other;
                            }
                        }
                    }
                }

                return best < distance;
            }
        }
    }
}
