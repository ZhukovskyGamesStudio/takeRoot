using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Продольные сети улиц: городские магистрали и то, чего на магистрали не хватило
    public class StreetNetworks {
        // Насколько конец одной улицы может не дотянуться до трубы под другой
        private const float Junction = 32f;

        private readonly DistrictPlan _plan;
        private readonly CityPlan _city;
        private readonly Vector2 _cityMin, _toCenter;
        private readonly RectInt _cityArea;
        private readonly IReadOnlyDictionary<CityStreet, RoadLine> _roads;

        public StreetNetworks(DistrictPlan plan, CityPlan city, Vector2Int cell, IReadOnlyDictionary<CityStreet, RoadLine> roads) {
            _plan = plan;
            _city = city;
            _roads = roads;
            _cityArea = CityCells.GetArea(cell);
            _cityMin = _cityArea.min;
            _toCenter = ToTiles(city.Center);
        }

        public Vector2 ToTiles(Vector2 point) => (point - _cityMin) * CityCells.TilesPerMeter;

        public bool HasCityMain(NetworkKind kind) => _city.Utilities.Mains.Any(m => m.Kind == kind && StreetMain.Cut(m.Points.Select(ToTiles).ToList(), _plan.Area).Count > 0);

        // Магистрали города в этой клетке: куски одной улицы вместе и, если надо, продлённые до потребителей. asKind — на чьём месте поперечника лежать
        public List<StreetMain> GetCityMains(NetworkKind kind, bool isOverhead = false, IEnumerable<Vector2> consumers = null, NetworkKind? asKind = null) {
            const float touching = 3f;
            Dictionary<RoadLine, List<(float from, float to, bool isForward, bool isTrunk)>> streets = new();
            List<StreetMain> mains = new();
            foreach (CityMain main in _city.Utilities.Mains.Where(m => m.Kind == kind && m.IsOverhead == isOverhead)) {
                List<Vector2> points = main.Points.Select(ToTiles).ToList();
                if (main.Street == null) {
                    mains.AddRange(CutOwnWay(points, asKind ?? kind, main.IsTrunk));
                    continue;
                }

                if (_roads.GetValueOrDefault(main.Street) is not { } road) {
                    continue;
                }

                float from = CityCurve.GetNearest(road.Points, points[0]).along, to = CityCurve.GetNearest(road.Points, points[^1]).along;
                if (Mathf.Abs(from - to) >= 1f) {
                    streets.TryAdd(road, new List<(float, float, bool, bool)>());
                    streets[road].Add((Mathf.Min(from, to), Mathf.Max(from, to), from < to, main.IsTrunk));
                }
            }

            ILookup<RoadLine, float> alongs = (consumers ?? new Vector2[0]).Select(c => (road: StreetMain.FindStreet(_plan, c), place: c)).Where(c => c.road != null).ToLookup(c => c.road, c => CityCurve.GetNearest(c.road.Points, c.place).along);
            foreach ((RoadLine road, List<(float from, float to, bool isForward, bool isTrunk)> pieces) in streets) {
                pieces.Sort((a, b) => a.from.CompareTo(b.from));
                List<(float from, float to, bool isForward, bool isBackward, bool isTrunk)> joined = new();
                foreach ((float from, float to, bool isForward, bool isTrunk) in pieces) {
                    if (joined.Count > 0 && from <= joined[^1].to + touching) {
                        (float from, float to, bool isForward, bool isBackward, bool isTrunk) last = joined[^1];
                        joined[^1] = (last.from, Mathf.Max(last.to, to), last.isForward, to > last.to ? !isForward : last.isBackward, last.isTrunk || isTrunk);
                    } else {
                        joined.Add((from, to, isForward, !isForward, isTrunk));
                    }
                }

                if (alongs.Contains(road)) {
                    joined[0] = (Mathf.Min(joined[0].from, alongs[road].Min()), joined[0].to, joined[0].isForward, joined[0].isBackward, joined[0].isTrunk);
                    joined[^1] = (joined[^1].from, Mathf.Max(joined[^1].to, alongs[road].Max()), joined[^1].isForward, joined[^1].isBackward, joined[^1].isTrunk);
                }

                float place = isOverhead ? StreetSection.GetPolePlace(road) : StreetSection.GetPlace(road, asKind ?? kind);
                foreach ((float from, float to, bool isForward, bool isBackward, bool isTrunk) in joined) {
                    foreach (StreetMain part in CutBeside(CityCurve.Cut(road.Points, from, to), place)) {
                        (part.Road, part.IsTrunk, part.IsFedAtStart, part.IsFedAtEnd) = (road, isTrunk, part.IsStartOutside && isForward, part.IsEndOutside && isBackward);
                        mains.Add(part);
                    }
                }
            }

            return mains;
        }

        // Место в поперечнике, а если там уже дом, то ближе к дороге
        private List<StreetMain> CutBeside(List<Vector2> middle, float place) {
            const int maxShift = 10;
            List<StreetMain> first = null;
            for (int shift = 0; shift <= maxShift && shift < Mathf.Max(1f, Mathf.Abs(place)); shift++) {
                List<StreetMain> parts = StreetMain.Cut(CityCurve.Shift(middle, place - Mathf.Sign(place) * shift), _plan.Area);
                if (parts.All(p => IsClear(p.Points))) {
                    return parts;
                }

                first ??= parts;
            }

            return first;
        }

        // Проездом или полем сети идут рядом, каждая на своём месте. Задело дом — вся полоса чуть сдвигается. Не обойти — дальше ведут уже по двору
        private IEnumerable<StreetMain> CutOwnWay(List<Vector2> points, NetworkKind kind, bool isTrunk) {
            float place = StreetSection.GetOwnPlace(kind);
            foreach (float shift in new[] { 0f, -4f, 4f, -8f, 8f, -12f, 12f }) {
                List<StreetMain> parts = StreetMain.Cut(CityCurve.Shift(points, place + shift), _plan.Area);
                if (!parts.All(p => IsClear(p.Points))) {
                    continue;
                }

                foreach (StreetMain part in parts) {
                    (part.IsFedAtStart, part.IsTrunk) = (part.IsStartOutside, isTrunk);
                }

                return parts;
            }

            return new StreetMain[0];
        }

        private bool IsClear(List<Vector2> points) {
            const float toWall = 2f;
            float length = CityCurve.GetLength(points);
            for (float along = 0f; along <= length; along += 1f) {
                Vector2 point = CityCurve.GetPoint(points, along).point;
                if (_plan.Houses.Any(h => point.x > h.Area.xMin - toWall && point.x < h.Area.xMax + toWall && point.y > h.Area.yMin - toWall && point.y < h.Area.yMax + toWall)) {
                    return false;
                }
            }

            return true;
        }

        // Своя труба под улицами, у которых есть потребители, до самого края карты. covered — где труба уже есть.
        // Вторая труба того же вида, уже после шкафа, лежит рядом с первой
        public List<StreetMain> LayAlong(IEnumerable<RoadLine> needed, NetworkKind kind, bool isSecond = false, IReadOnlyCollection<RoadLine> covered = null) {
            const float besideFirst = 1.4f;
            List<RoadLine> streets = _plan.Roads.Where(r => r.IsStreet && !r.IsTrack).ToList(), chosen = needed.Where(r => r != null).Distinct().ToList();
            for (int i = 0; i < chosen.Count; i++) {
                // Улица внутри клетки питается от той, в которую упирается
                if (!Cut(chosen[i], 0f).Any(p => p.IsStartOutside || p.IsEndOutside)) {
                    const float meeting = 3f;
                    RoadLine road = chosen[i];
                    IEnumerable<RoadLine> next = streets.Where(s => s != road && new[] { road.Points[0], road.Points[^1] }.Any(e => CityCurve.GetNearest(s.Points, e).distance < meeting) || s != road && new[] { s.Points[0], s.Points[^1] }.Any(e => CityCurve.GetNearest(road.Points, e).distance < meeting));
                    if (!next.Any(n => chosen.Contains(n) || covered != null && covered.Contains(n)) && next.OrderByDescending(s => s.Width).FirstOrDefault() is { } wide) {
                        chosen.Add(wide);
                    }
                }
            }

            return chosen.SelectMany(r => {
                float place = StreetSection.GetPlace(r, kind);
                return Cut(r, isSecond ? place + Mathf.Sign(place) * besideFirst : place);
            }).ToList();
        }

        private IEnumerable<StreetMain> Cut(RoadLine road, float place) {
            List<StreetMain> parts = CutBeside(road.Points, place);
            parts.ForEach(p => p.Road = road);
            return parts;
        }

        // Трубы разных улиц сходятся на перекрёстках. Что не дотянулось — продлевается, что торчит — срезается
        public NetworkTree Connect(NetworkKind kind, List<StreetMain> mains) {
            List<List<Vector2>> wide = mains.Select(Extend).ToList();
            for (int i = 0; i < mains.Count; i++) {
                float before = mains[i].IsStartOutside ? 0f : Junction, length = CityCurve.GetLength(mains[i].Points), all = CityCurve.GetLength(wide[i]);
                List<float> meetings = Enumerable.Range(0, mains.Count).Where(j => j != i).SelectMany(j => GetMeetings(wide[i], wide[j])).ToList();
                float start = mains[i].IsStartOutside ? 0f : GetEnd(meetings, before), end = mains[i].IsEndOutside ? all : GetEnd(meetings, before + length);
                mains[i].Points = end - start > 1f ? CityCurve.Cut(wide[i], start, end) : CityCurve.Cut(wide[i], before, before + length);
            }

            NetworkTree tree = new(kind);
            foreach (StreetMain main in mains) {
                NetworkLink link = tree.Add(CreateEnd(main.Points[0], main.IsStartOutside, main.IsFedAtStart), CreateEnd(main.Points[^1], main.IsEndOutside, main.IsFedAtEnd), main.Points);
                (link.IsStreet, link.IsTrunk) = (true, main.IsTrunk);
            }

            JoinCrossings(tree);
            foreach (NetworkNode node in tree.Nodes.Where(n => n.IsSource).ToList()) {
                tree.Roots.Add(node);
            }

            return tree;

            NetworkNode CreateEnd(Vector2 point, bool isOutside, bool isFed) => new() { Kind = kind, Type = isOutside ? NetworkNodeType.Edge : NetworkNodeType.Joint, Position = point, IsSource = isFed };
        }

        private static List<Vector2> Extend(StreetMain main) {
            List<Vector2> points = main.Points.ToList();
            if (!main.IsStartOutside) {
                points.Insert(0, points[0] + (points[0] - points[1]).normalized * Junction);
            }

            if (!main.IsEndOutside) {
                points.Add(points[^1] + (points[^1] - points[^2]).normalized * Junction);
            }

            return points;
        }

        private static float GetEnd(List<float> meetings, float end) => meetings.Where(m => Mathf.Abs(m - end) <= Junction).OrderBy(m => Mathf.Abs(m - end)).Append(end).First();

        // На каких расстояниях от начала первой линии её пересекает вторая
        private static IEnumerable<float> GetMeetings(List<Vector2> a, List<Vector2> b) {
            float along = 0f;
            for (int i = 1; i < a.Count; i++) {
                Vector2 way = a[i] - a[i - 1];
                for (int j = 1; j < b.Count; j++) {
                    Vector2 other = b[j] - b[j - 1], offset = b[j - 1] - a[i - 1];
                    float cross = way.x * other.y - way.y * other.x;
                    if (Mathf.Abs(cross) < 0.001f) {
                        continue;
                    }

                    float part = (offset.x * other.y - offset.y * other.x) / cross, otherPart = (offset.x * way.y - offset.y * way.x) / cross;
                    if (part is >= 0f and <= 1f && otherPart is >= 0f and <= 1f) {
                        yield return along + way.magnitude * part;
                    }
                }

                along += way.magnitude;
            }
        }

        private static void JoinCrossings(NetworkTree tree) {
            const float same = 1f;
            List<Vector2> meetings = new();
            for (int i = 0; i < tree.Links.Count; i++) {
                for (int j = i + 1; j < tree.Links.Count; j++) {
                    List<Vector2> a = tree.Links[i].Points, b = tree.Links[j].Points;
                    meetings.AddRange(GetMeetings(a, b).Concat(new[] { b[0], b[^1] }.Select(e => CityCurve.GetNearest(a, e)).Where(n => n.distance < same).Select(n => n.along))
                        .Concat(new[] { a[0], a[^1] }.Where(e => CityCurve.GetNearest(b, e).distance < same).Select(e => CityCurve.GetNearest(a, e).along)).Select(m => CityCurve.GetPoint(a, m).point));
                }
            }

            foreach (Vector2 meeting in meetings) {
                NetworkNode joint = null;
                foreach (NetworkLink link in tree.Links.Where(l => CityCurve.GetNearest(l.Points, meeting).distance < same).ToList()) {
                    if (!tree.Links.Contains(link) || link.A == joint || link.B == joint) {
                        continue;
                    }

                    NetworkNode node = tree.Split(link, CityCurve.GetNearest(link.Points, meeting).along);
                    joint ??= node;
                    if (node != joint) {
                        tree.Replace(node, joint);
                    }
                }
            }
        }

        // Куски, до которых магистраль города не дошла, питаются с того края, где улица важнее
        public void FeedFromEdges(NetworkTree tree) {
            foreach (HashSet<NetworkNode> part in tree.GetComponents().Where(c => !c.Overlaps(tree.Roots))) {
                NetworkNode best = part.Where(n => n.Type == NetworkNodeType.Edge).OrderByDescending(e => StreetMain.FindStreet(_plan, e.Position)?.Width ?? 0f).ThenBy(e => (e.Position - _toCenter).sqrMagnitude).FirstOrDefault();
                if (best != null) {
                    best.IsSource = true;
                    tree.Roots.Add(best);
                }
            }
        }
    }
}
