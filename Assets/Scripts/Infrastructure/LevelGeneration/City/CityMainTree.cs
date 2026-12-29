using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Одна сеть на графе улиц: растёт от станции, новая ветка отходит от уже проложенной трубы
    public class CityMainTree {
        // Ноль — самые короткие трубы, единица — самый короткий путь от станции до каждого
        private const float DepthWeight = 0.3f;

        // Ствол — то, от чего питается заметная часть города
        private const float TrunkShare = 0.12f;
        private const int MinTrunkLoad = 5;

        private readonly CityStreetGraph _graph;
        private readonly float[] _costs, _depths;
        private readonly bool[] _isInTree;

        // Ребро, по которому пришли в узел, и сколько потребителей за узлом
        private readonly int[] _arrivals, _loads;
        private readonly List<int> _order = new();
        private readonly List<(int edge, int from, bool isTrunk)> _pieces = new();
        private int _targets;

        public CityMainTree(CityStreetGraph graph, Func<CityGraphEdge, float> getCost) {
            _graph = graph;
            _costs = graph.Edges.Select(e => getCost(e) * e.Length).ToArray();
            _depths = new float[graph.Nodes.Count];
            _isInTree = new bool[graph.Nodes.Count];
            _arrivals = new int[graph.Nodes.Count];
            _loads = new int[graph.Nodes.Count];
        }

        public void Grow(List<(int node, float penalty)> sources, HashSet<int> targets) {
            float[] labels = new float[_graph.Nodes.Count];
            Array.Fill(labels, float.MaxValue);
            Array.Fill(_arrivals, -1);
            CityHeap heap = new();
            foreach ((int node, float penalty) in sources) {
                labels[node] = penalty;
                heap.Push(penalty, node);
            }

            _targets = targets.Count;
            int left = targets.Count;
            while (heap.Count > 0 && left > 0) {
                (float cost, int node) = heap.Pop();
                if (cost > labels[node]) {
                    continue;
                }

                if (targets.Contains(node) && !_isInTree[node]) {
                    left -= Attach(node, targets, labels, heap);
                    continue;
                }

                foreach (int edge in _graph.Links[node]) {
                    int next = _graph.Edges[edge].GetOther(node);
                    float nextCost = cost + _costs[edge];
                    if (!_isInTree[next] && nextCost < labels[next]) {
                        labels[next] = nextCost;
                        _arrivals[next] = edge;
                        heap.Push(nextCost, next);
                    }
                }
            }

            for (int i = _order.Count - 1; i >= 0; i--) {
                int node = _order[i];
                _loads[node] += targets.Contains(node) ? 1 : 0;
                if (_arrivals[node] >= 0) {
                    _loads[_graph.Edges[_arrivals[node]].GetOther(node)] += _loads[node];
                }
            }

            foreach (int node in _order.Where(n => _arrivals[n] >= 0)) {
                _pieces.Add((_arrivals[node], _graph.Edges[_arrivals[node]].GetOther(node), _loads[node] >= Mathf.Max(MinTrunkLoad, _targets * TrunkShare)));
            }
        }

        // Возвращает, сколько целей подключили по дороге
        private int Attach(int target, HashSet<int> targets, float[] labels, CityHeap heap) {
            List<int> path = new();
            for (int node = target; !_isInTree[node]; node = _graph.Edges[_arrivals[node]].GetOther(node)) {
                path.Add(node);
                if (_arrivals[node] < 0) {
                    break;
                }
            }

            for (int i = path.Count - 1; i >= 0; i--) {
                int node = path[i], edge = _arrivals[node];
                _depths[node] = edge < 0 ? 0f : _depths[_graph.Edges[edge].GetOther(node)] + _costs[edge];
                _isInTree[node] = true;
                _order.Add(node);
                labels[node] = _depths[node] * DepthWeight;
                heap.Push(labels[node], node);
            }

            return path.Count(targets.Contains);
        }

        // Воду закольцовывают: короткая перемычка между концами веток, чтобы при аварии она пришла с другой стороны
        public void AddLoops() {
            const float maxLength = 500f, minGain = 3f, minRound = 1000f, apart = 350f;
            const int maxLoops = 10;
            int count = _graph.Nodes.Count;
            float[] labels = new float[count];
            int[] origins = new int[count], arrivals = new int[count];
            Array.Fill(labels, float.MaxValue);
            CityHeap heap = new();
            foreach (int node in _order) {
                labels[node] = 0f;
                origins[node] = node;
                arrivals[node] = -1;
                heap.Push(0f, node);
            }

            while (heap.Count > 0) {
                (float cost, int node) = heap.Pop();
                if (cost > labels[node]) {
                    continue;
                }

                foreach (int edge in _graph.Links[node].Where(e => _graph.Edges[e].Street != null)) {
                    int next = _graph.Edges[edge].GetOther(node);
                    if (cost + _costs[edge] < labels[next]) {
                        labels[next] = cost + _costs[edge];
                        origins[next] = origins[node];
                        arrivals[next] = edge;
                        heap.Push(labels[next], next);
                    }
                }
            }

            HashSet<int> used = _pieces.Select(p => p.edge).ToHashSet();
            List<(float gain, int edge)> links = new();
            for (int edge = 0; edge < _graph.Edges.Count; edge++) {
                CityGraphEdge link = _graph.Edges[edge];
                if (link.Street == null || used.Contains(edge) || labels[link.From] > maxLength || labels[link.To] > maxLength || origins[link.From] == origins[link.To]) {
                    continue;
                }

                float length = labels[link.From] + _costs[edge] + labels[link.To], round = GetTreeDistance(origins[link.From], origins[link.To]);
                if (length < maxLength && round > minRound && round / length > minGain) {
                    links.Add((round / (length + 100f), edge));
                }
            }

            List<Vector2> loops = new();
            foreach (int edge in links.OrderByDescending(l => l.gain).ThenBy(l => l.edge).Select(l => l.edge)) {
                CityGraphEdge link = _graph.Edges[edge];
                if (loops.Count >= maxLoops || loops.Any(l => Vector2.Distance(l, _graph.Nodes[link.From]) < apart)) {
                    continue;
                }

                loops.Add(_graph.Nodes[link.From]);
                List<(int edge, int from, bool isTrunk)> path = new() { (edge, link.From, false) };
                for (int node = link.From; arrivals[node] >= 0; node = path[0].from) {
                    path.Insert(0, (arrivals[node], _graph.Edges[arrivals[node]].GetOther(node), false));
                }

                for (int node = link.To; arrivals[node] >= 0; node = _graph.Edges[arrivals[node]].GetOther(node)) {
                    path.Add((arrivals[node], node, false));
                }

                if (path.All(p => used.Add(p.edge))) {
                    _pieces.AddRange(path);
                }
            }
        }

        private float GetTreeDistance(int a, int b) {
            float length = 0f;
            while (a != b) {
                // Выше поднимается тот, кто дальше от станции
                int lower = _depths[a] >= _depths[b] ? a : b;
                if (_arrivals[lower] < 0) {
                    return float.MaxValue;
                }

                length += _costs[_arrivals[lower]];
                int upper = _graph.Edges[_arrivals[lower]].GetOther(lower);
                (a, b) = lower == a ? (upper, b) : (a, upper);
            }

            return length;
        }

        // Куски от развилки до развилки. На другой улице начинается новый кусок
        public List<CityMain> CreateMains(NetworkKind kind) {
            Dictionary<int, List<int>> starts = new(), ends = new();
            for (int i = 0; i < _pieces.Count; i++) {
                Add(starts, _pieces[i].from, i);
                Add(ends, _graph.Edges[_pieces[i].edge].GetOther(_pieces[i].from), i);
            }

            List<CityMain> mains = new();
            for (int i = 0; i < _pieces.Count; i++) {
                if (FindPrevious(i) >= 0) {
                    continue;
                }

                CityStreet street = GetEdge(i).Street;
                CityMain main = new() { Kind = kind, Points = new List<Vector2>(), Street = street, IsTrunk = _pieces[i].isTrunk, IsOverhead = kind == NetworkKind.MidVoltage && street is { IsRural: true } };
                for (int piece = i; piece >= 0; piece = FindNext(piece)) {
                    IEnumerable<Vector2> points = GetEdge(piece).Points;
                    foreach (Vector2 point in GetEdge(piece).From == _pieces[piece].from ? points : points.Reverse()) {
                        AddPoint(main.Points, point);
                    }
                }

                mains.Add(main);
            }

            return mains;

            CityGraphEdge GetEdge(int piece) => _graph.Edges[_pieces[piece].edge];

            int FindNext(int piece) => FindOnly(GetEdge(piece).GetOther(_pieces[piece].from), piece, starts);

            int FindPrevious(int piece) => FindOnly(_pieces[piece].from, piece, ends);

            // Единственный сосед через узел, если это та же труба под той же улицей
            int FindOnly(int node, int piece, Dictionary<int, List<int>> sides) {
                if (!starts.TryGetValue(node, out List<int> after) || !ends.TryGetValue(node, out List<int> before) || after.Count != 1 || before.Count != 1) {
                    return -1;
                }

                int other = sides[node][0];
                return other != piece && GetEdge(other).Street == GetEdge(piece).Street && GetEdge(other).IsDrive == GetEdge(piece).IsDrive && _pieces[other].isTrunk == _pieces[piece].isTrunk ? other : -1;
            }

            static void Add(Dictionary<int, List<int>> pieces, int node, int piece) {
                if (!pieces.TryGetValue(node, out List<int> list)) {
                    pieces[node] = list = new List<int>();
                }

                list.Add(piece);
            }
        }

        // Точку посреди прямой выкидываем
        private static void AddPoint(List<Vector2> points, Vector2 point) {
            const float same = 0.01f, bend = 0.02f;
            if (points.Count > 0 && Vector2.Distance(points[^1], point) < same) {
                return;
            }

            if (points.Count > 1) {
                Vector2 last = points[^1] - points[^2], next = point - points[^1];
                if (Vector2.Dot(last, next) > 0f && Mathf.Abs(last.x * next.y - last.y * next.x) < bend * last.magnitude) {
                    points.RemoveAt(points.Count - 1);
                }
            }

            points.Add(point);
        }
    }
}
