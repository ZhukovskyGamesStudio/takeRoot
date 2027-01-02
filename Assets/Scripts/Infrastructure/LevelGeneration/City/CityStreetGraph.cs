using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Улицы и проезды как граф. Общих вершин на перекрёстках у ломаных нет, поэтому перекрёстки ищутся заново
    public class CityStreetGraph {
        // Узлы стоят и посреди квартала, чтобы ветка могла кончиться не только на перекрёстке
        private const float NodeStep = 40f, SameNode = 1.5f, DriveWidth = 6f, JointGap = 2.5f;
        private const int HashSize = 32;

        public readonly List<Vector2> Nodes = new();
        public readonly List<CityGraphEdge> Edges = new();

        // Рёбра, которые сходятся в узле
        public readonly List<List<int>> Links = new();

        private readonly List<Line> _lines = new();
        private readonly Dictionary<Vector2Int, List<(int line, int segment)>> _hash = new();

        // Пока граф собирается, узлы сливаются
        private readonly List<int> _parents = new();
        private readonly List<Vector2> _points = new();

        public CityStreetGraph(CityPlan plan, bool hasDrives = true) {
            foreach (CityStreet street in plan.Streets.Where(s => s.Points.Count > 1)) {
                _lines.Add(new Line(street.Points, street, street.Width));
            }

            foreach (CityDrive drive in plan.Drives.Where(d => hasDrives && d.Points.Count > 1)) {
                _lines.Add(new Line(drive.Points, null, DriveWidth));
            }

            FillHash();
            JoinEnds();
            JoinCrossings();
            CreateEdges();
        }

        public int AddNode(Vector2 point) {
            Nodes.Add(point);
            Links.Add(new List<int>());
            return Nodes.Count - 1;
        }

        // Точки идут от from к to
        public void AddEdge(int from, int to, List<Vector2> points, CityStreet street, bool isDrive) {
            Links[from].Add(Edges.Count);
            Links[to].Add(Edges.Count);
            Edges.Add(new CityGraphEdge { From = from, To = to, Points = points, Street = street, IsDrive = isDrive, Length = CityCurve.GetLength(points) });
        }

        // Куда можно доехать от узла
        public bool[] FindReach(int start) {
            bool[] reach = new bool[Nodes.Count];
            Stack<int> stack = new();
            stack.Push(start);
            reach[start] = true;
            while (stack.Count > 0) {
                int node = stack.Pop();
                foreach (int next in Links[node].Select(e => Edges[e].GetOther(node)).Where(n => !reach[n])) {
                    reach[next] = true;
                    stack.Push(next);
                }
            }

            return reach;
        }

        private void FillHash() {
            for (int line = 0; line < _lines.Count; line++) {
                List<Vector2> points = _lines[line].Points;
                for (int i = 1; i < points.Count; i++) {
                    Vector2Int min = GetHash(Vector2.Min(points[i - 1], points[i])), max = GetHash(Vector2.Max(points[i - 1], points[i]));
                    foreach (Vector2Int cell in new RectInt(min, max - min + Vector2Int.one).GetCells()) {
                        if (!_hash.TryGetValue(cell, out List<(int, int)> list)) {
                            _hash[cell] = list = new List<(int, int)>();
                        }

                        list.Add((line, i));
                    }
                }
            }
        }

        private static Vector2Int GetHash(Vector2 point) => Vector2Int.FloorToInt(point / HashSize);

        // Конец улицы у другой улицы. Он может не доходить до её оси
        private void JoinEnds() {
            for (int line = 0; line < _lines.Count; line++) {
                Line own = _lines[line];
                foreach (bool isStart in new[] { true, false }) {
                    Vector2 end = isStart ? own.Points[0] : own.Points[^1];
                    RectInt around = new(GetHash(end) - Vector2Int.one, Vector2Int.one * 3);
                    foreach (int other in around.GetCells().Where(_hash.ContainsKey).SelectMany(c => _hash[c]).Select(s => s.line).Distinct().Where(l => l != line).ToList()) {
                        (float distance, float along) = CityCurve.GetNearest(_lines[other].Points, end);
                        if (distance <= _lines[other].Width / 2f + JointGap) {
                            Unite(AddCut(own, isStart ? 0f : own.Length), AddCut(_lines[other], along));
                        }
                    }
                }
            }
        }

        private void JoinCrossings() {
            foreach (List<(int line, int segment)> segments in _hash.Values) {
                for (int i = 0; i < segments.Count; i++) {
                    for (int j = i + 1; j < segments.Count; j++) {
                        Line a = _lines[segments[i].line], b = _lines[segments[j].line];
                        if (a == b) {
                            continue;
                        }

                        (int first, int second) = (segments[i].segment, segments[j].segment);
                        Vector2 from = a.Points[first - 1], along = a.Points[first] - from, start = b.Points[second - 1], way = b.Points[second] - start;
                        float cross = along.x * way.y - along.y * way.x;
                        if (Mathf.Abs(cross) < 0.001f) {
                            continue;
                        }

                        Vector2 offset = start - from;
                        float part = (offset.x * way.y - offset.y * way.x) / cross, otherPart = (offset.x * along.y - offset.y * along.x) / cross;
                        if (part is >= 0f and <= 1f && otherPart is >= 0f and <= 1f) {
                            Unite(AddCut(a, a.Alongs[first - 1] + part * along.magnitude), AddCut(b, b.Alongs[second - 1] + otherPart * way.magnitude));
                        }
                    }
                }
            }
        }

        private int AddCut(Line line, float along) {
            foreach ((float place, int node) in line.Cuts) {
                if (Mathf.Abs(place - along) < SameNode) {
                    return node;
                }
            }

            _parents.Add(_parents.Count);
            _points.Add(CityCurve.GetPoint(line.Points, along).point);
            line.Cuts.Add((along, _parents.Count - 1));
            return _parents.Count - 1;
        }

        private int Find(int node) {
            while (_parents[node] != node) {
                node = _parents[node] = _parents[_parents[node]];
            }

            return node;
        }

        // Узел остаётся на оси той улицы, в которую упёрлись
        private void Unite(int node, int target) => _parents[Find(node)] = Find(target);

        private void CreateEdges() {
            foreach (Line line in _lines) {
                AddCut(line, 0f);
                AddCut(line, line.Length);
                line.Cuts.Sort((a, b) => a.along.CompareTo(b.along));
                for (int i = line.Cuts.Count - 1; i > 0; i--) {
                    float from = line.Cuts[i - 1].along, length = line.Cuts[i].along - from;
                    int parts = Mathf.CeilToInt(length / NodeStep);
                    for (int part = 1; part < parts; part++) {
                        AddCut(line, from + length * part / parts);
                    }
                }

                line.Cuts.Sort((a, b) => a.along.CompareTo(b.along));
            }

            Dictionary<int, int> numbers = new();
            foreach (Line line in _lines) {
                for (int i = 1; i < line.Cuts.Count; i++) {
                    int from = GetNumber(line.Cuts[i - 1].node), to = GetNumber(line.Cuts[i].node);
                    if (from == to) {
                        continue;
                    }

                    List<Vector2> points = CityCurve.Cut(line.Points, line.Cuts[i - 1].along, line.Cuts[i].along);
                    Snap(points, 0, Nodes[from]);
                    Snap(points, points.Count, Nodes[to]);
                    AddEdge(from, to, points, line.Street, line.Street == null);
                }
            }

            int GetNumber(int node) {
                int root = Find(node);
                if (!numbers.TryGetValue(root, out int number)) {
                    numbers[root] = number = AddNode(_points[root]);
                }

                return number;
            }
        }

        private static void Snap(List<Vector2> points, int index, Vector2 node) {
            const float same = 0.5f;
            int nearest = index == 0 ? 0 : index - 1;
            if (Vector2.Distance(points[nearest], node) < same) {
                points[nearest] = node;
            } else {
                points.Insert(index, node);
            }
        }

        private class Line {
            public readonly List<Vector2> Points;
            public readonly CityStreet Street;
            public readonly float Width, Length;
            public readonly float[] Alongs;
            public readonly List<(float along, int node)> Cuts = new();

            public Line(List<Vector2> points, CityStreet street, float width) {
                Points = points;
                Street = street;
                Width = width;
                Alongs = new float[points.Count];
                for (int i = 1; i < points.Count; i++) {
                    Alongs[i] = Alongs[i - 1] + Vector2.Distance(points[i - 1], points[i]);
                }

                Length = Alongs[^1];
            }
        }
    }

    public class CityGraphEdge {
        public int From, To;
        public List<Vector2> Points;

        // null у проезда и у трассы через поле
        public CityStreet Street;
        public bool IsDrive;
        public float Length;

        public int GetOther(int node) => node == From ? To : From;
    }
}
