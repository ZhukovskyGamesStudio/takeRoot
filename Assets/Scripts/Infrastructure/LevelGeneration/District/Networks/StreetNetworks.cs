using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Соединяет трубы разных улиц на перекрёстке
    public static class StreetNetworks {
        // Насколько конец одной улицы может не дотянуться до трубы под другой
        private const float Junction = 32f;

        // Трубы разных улиц сходятся на перекрёстках. Что не дотянулось — продлевается, что торчит — срезается
        public static NetworkTree Connect(NetworkKind kind, List<StreetMain> mains) {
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
    }
}
