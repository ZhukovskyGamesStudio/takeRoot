using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Продольные сети улиц: городские магистрали и то, чего на магистрали не хватило
    public class StreetNetworks {
        // Насколько конец одной улицы может не дотянуться до трубы под другой
        private const float Junction = 26f;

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

        // Магистрали города, которые лежат под землёй в этой клетке
        public List<StreetMain> GetCityMains(NetworkKind kind) {
            List<StreetMain> mains = new();
            foreach (CityMain main in _city.Utilities.Mains.Where(m => m.Kind == kind && !m.IsOverhead)) {
                List<Vector2> points = main.Points.Select(ToTiles).ToList();
                RoadLine road = main.Street != null ? _roads.GetValueOrDefault(main.Street) : null;
                if (road != null) {
                    float from = CityCurve.GetNearest(road.Points, points[0]).along, to = CityCurve.GetNearest(road.Points, points[^1]).along;
                    if (Mathf.Abs(from - to) < 1f) {
                        continue;
                    }

                    points = CityCurve.Shift(CityCurve.Cut(road.Points, Mathf.Min(from, to), Mathf.Max(from, to)), StreetSection.GetPlace(road, kind));
                    if (from > to) {
                        points.Reverse();
                    }
                }

                foreach (StreetMain part in StreetMain.Cut(points, _plan.Area)) {
                    // Магистраль течёт от начала к концу: где она входит в клетку, там и источник
                    part.IsFedAtStart = part.IsStartOutside;
                    part.IsTrunk = main.IsTrunk;
                    part.Road = road;
                    mains.Add(part);
                }
            }

            return mains;
        }

        // Своя труба под улицами, у которых есть потребители, до самого края карты
        // Вторая труба того же вида, уже после шкафа, лежит рядом с первой
        public List<StreetMain> LayAlong(IEnumerable<RoadLine> needed, NetworkKind kind, bool isSecond = false) {
            const float besideFirst = 1.4f;
            List<RoadLine> streets = _plan.Roads.Where(r => r.IsStreet && !r.IsTrack).ToList(), chosen = needed.Where(r => r != null).Distinct().ToList();
            for (int i = 0; i < chosen.Count; i++) {
                // Улица внутри клетки питается от той, в которую упирается
                if (!Cut(chosen[i], 0f).Any(p => p.IsStartOutside || p.IsEndOutside)) {
                    const float meeting = 3f;
                    RoadLine road = chosen[i];
                    IEnumerable<RoadLine> next = streets.Where(s => s != road && new[] { road.Points[0], road.Points[^1] }.Any(e => CityCurve.GetNearest(s.Points, e).distance < meeting) || s != road && new[] { s.Points[0], s.Points[^1] }.Any(e => CityCurve.GetNearest(road.Points, e).distance < meeting));
                    if (!next.Any(chosen.Contains) && next.OrderByDescending(s => s.Width).FirstOrDefault() is { } wide) {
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
            List<StreetMain> parts = StreetMain.Cut(CityCurve.Shift(road.Points, place), _plan.Area);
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
