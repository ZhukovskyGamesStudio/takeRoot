using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Одна сеть клетки, пока её прокладывают. Корни — то, откуда она питается: край карты, будка, тепловой пункт, шкаф
    public class NetworkTree {
        public readonly NetworkKind Kind;
        public readonly List<NetworkLink> Links = new();
        public readonly HashSet<NetworkNode> Roots = new();

        public NetworkTree(NetworkKind kind) {
            Kind = kind;
        }

        public IEnumerable<NetworkNode> Nodes => Links.SelectMany(l => new[] { l.A, l.B }).Concat(Roots).Distinct();

        public IEnumerable<NetworkLink> GetLinks(NetworkNode node) => Links.Where(l => l.A == node || l.B == node);

        public NetworkLink Add(NetworkNode a, NetworkNode b, List<Vector2> points) {
            NetworkLink link = new() { A = a, B = b, Points = points };
            Links.Add(link);
            return link;
        }

        // Куски сети, никак не связанные между собой
        public List<HashSet<NetworkNode>> GetComponents() {
            ILookup<NetworkNode, NetworkNode> near = Links.SelectMany(l => new[] { (l.A, l.B), (A: l.B, B: l.A) }).ToLookup(p => p.A, p => p.B);
            List<HashSet<NetworkNode>> components = new();
            foreach (NetworkNode node in Nodes.Where(n => !components.Any(c => c.Contains(n)))) {
                HashSet<NetworkNode> component = new() { node };
                Stack<NetworkNode> left = new(component);
                while (left.Count > 0) {
                    foreach (NetworkNode next in near[left.Pop()].Where(component.Add)) {
                        left.Push(next);
                    }
                }

                components.Add(component);
            }

            return components;
        }

        public void Absorb(NetworkTree other) {
            Links.AddRange(other.Links);
            Roots.UnionWith(other.Roots);
        }

        // Провода на столбах не в счёт: к ним траншеей не придёшь
        public (NetworkLink link, float along, float distance) FindNearest(Vector2 point) {
            (NetworkLink link, float along, float distance) best = (null, 0f, float.MaxValue);
            foreach (NetworkLink link in Links.Where(l => !l.IsOverhead)) {
                (float distance, float along) = CityCurve.GetNearest(link.Points, point);
                if (distance < best.distance) {
                    best = (link, along, distance);
                }
            }

            return best;
        }

        // Узел на куске сети. Почти у самого конца второй рядом не нужен
        public NetworkNode Split(NetworkLink link, float along, float reach = 1.5f) {
            float length = link.Length;
            if (along < reach && CanJoin(link.A)) {
                return link.A;
            }

            if (length - along < reach && CanJoin(link.B)) {
                return link.B;
            }

            along = Mathf.Clamp(along, Mathf.Min(1f, length / 3f), length - Mathf.Min(1f, length / 3f));
            NetworkNode node = new() { Kind = Kind, Type = NetworkNodeType.Joint, Position = CityCurve.GetPoint(link.Points, along).point };
            List<Vector2> rest = CutPoints(link.Points, along, length);
            Links.Add(new NetworkLink { A = node, B = link.B, Points = rest, IsOverhead = link.IsOverhead, IsTrunk = link.IsTrunk, IsStreet = link.IsStreet });
            link.Points = CutPoints(link.Points, 0f, along);
            link.B = node;
            return node;
        }

        // Два узла на одном месте становятся одним
        public void Replace(NetworkNode extra, NetworkNode node) {
            foreach (NetworkLink link in GetLinks(extra).ToList()) {
                if (link.A == extra) {
                    link.A = node;
                    link.Points[0] = node.Position;
                }

                if (link.B == extra) {
                    link.B = node;
                    link.Points[^1] = node.Position;
                }
            }

            Links.RemoveAll(l => l.A == l.B);
        }

        // В самом доме, на краю карты и у решётки труб не соединяют
        private static bool CanJoin(NetworkNode node) => node.Type is not (NetworkNodeType.Inlet or NetworkNodeType.Edge or NetworkNodeType.DrainGrate);

        private static List<Vector2> CutPoints(List<Vector2> points, float from, float to) {
            const float same = 0.01f;
            List<Vector2> result = CityCurve.Cut(points, from, to);
            for (int i = result.Count - 1; i > 0; i--) {
                if (result.Count > 2 && Vector2.Distance(result[i], result[i - 1]) < same) {
                    result.RemoveAt(i == result.Count - 1 ? i - 1 : i);
                }
            }

            return result;
        }

        // Хвосты, которые ни к чему не ведут
        public void Prune(System.Func<NetworkNode, bool> isNeeded) {
            while (true) {
                Dictionary<NetworkNode, int> degrees = new();
                foreach (NetworkNode node in Links.SelectMany(l => new[] { l.A, l.B })) {
                    degrees[node] = degrees.GetValueOrDefault(node) + 1;
                }

                if (Links.RemoveAll(l => IsTail(l.A) || IsTail(l.B)) == 0) {
                    return;
                }

                bool IsTail(NetworkNode node) => degrees[node] == 1 && !Roots.Contains(node) && !isNeeded(node);
            }
        }

        // Прямой узел без ответвлений ничего не значит: два куска снова становятся одним
        public void Merge() {
            foreach (NetworkNode node in Nodes.Where(n => n.Type == NetworkNodeType.Joint && !Roots.Contains(n)).ToList()) {
                List<NetworkLink> near = GetLinks(node).ToList();
                if (near.Count != 2 || near[0].IsOverhead != near[1].IsOverhead || near[0].A == near[0].B || near[1].A == near[1].B) {
                    continue;
                }

                List<Vector2> first = near[0].B == node ? near[0].Points : Enumerable.Reverse(near[0].Points).ToList(), second = near[1].A == node ? near[1].Points : Enumerable.Reverse(near[1].Points).ToList();
                NetworkNode from = near[0].GetOther(node), to = near[1].GetOther(node);
                if (from == to) {
                    continue;
                }

                Links.Remove(near[1]);
                near[0].Points = RemoveStraight(first.Concat(second.Skip(1)).ToList());
                (near[0].A, near[0].B) = (from, to);
            }
        }

        public static List<Vector2> RemoveStraight(List<Vector2> points) {
            const float straight = 0.9999f, same = 0.01f;
            List<Vector2> result = new() { points[0] };
            for (int i = 1; i < points.Count - 1; i++) {
                Vector2 before = points[i] - result[^1], after = points[i + 1] - points[i];
                if (before.magnitude > same && (after.magnitude < same || Vector2.Dot(before.normalized, after.normalized) < straight)) {
                    result.Add(points[i]);
                }
            }

            result.Add(points[^1]);
            return result;
        }

        // Каждый кусок поворачивается от корня: оттуда приходит всё живое. Куда питание не дошло, того нет
        public List<NetworkLine> GetLines() {
            Dictionary<NetworkNode, float> distances = Roots.ToDictionary(r => r, _ => 0f);
            ILookup<NetworkNode, NetworkLink> near = Links.SelectMany(l => new[] { (node: l.A, link: l), (node: l.B, link: l) }).ToLookup(p => p.node, p => p.link);
            HashSet<NetworkNode> done = new();
            while (true) {
                NetworkNode next = null;
                foreach ((NetworkNode node, float distance) in distances) {
                    if (!done.Contains(node) && (next == null || distance < distances[next])) {
                        next = node;
                    }
                }

                if (next == null) {
                    break;
                }

                done.Add(next);
                foreach (NetworkLink link in near[next]) {
                    NetworkNode other = link.GetOther(next);
                    float distance = distances[next] + link.Length;
                    if (distance < distances.GetValueOrDefault(other, float.MaxValue)) {
                        distances[other] = distance;
                    }
                }
            }

            return Links.Where(l => l.A != l.B && distances.ContainsKey(l.A) && distances.ContainsKey(l.B)).Select(l => {
                bool isForward = distances[l.A] <= distances[l.B];
                return new NetworkLine {
                    Kind = Kind, From = isForward ? l.A : l.B, To = isForward ? l.B : l.A, Points = isForward ? l.Points : Enumerable.Reverse(l.Points).ToList(), IsOverhead = l.IsOverhead, IsTrunk = l.IsTrunk, IsStreet = l.IsStreet
                };
            }).ToList();
        }
    }
}
