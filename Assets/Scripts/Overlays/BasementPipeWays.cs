using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Трубы подвала на экране. Труба, которая поднимается к потолку и уходит вглубь, на экране идёт вверх и возвращается по себе же:
// такие хвосты убираются. Линия кончается у прибора, под стрелкой или на другой линии, а чужие линии и стрелки не лежат друг на друге
public class BasementPipeWays {
    public const int Size = 32;

    // Стрелка: сколько точек она занимает в стороны от своего места
    private const int ArrowAcross = 5, ArrowAlong = 8;

    // Насколько можно отвести линию от её места, чтобы она не слилась с чужой, и с каким шагом искать
    private const int MaxShift = 28, ShiftStep = 2;

    // Короче этого кусок между двумя поворотами не видно
    private const int ShortestPiece = 4;

    // Линия легла на чужую, стрелка на линию; линии пересеклись; каждая точка сдвига
    private const float OverlapCost = 10f, CrossingCost = 1.5f, ShiftCost = 0.05f;

    // Прямой кусок трубы и то, что от него видно
    public class Stroke {
        public BasementPipe Pipe;
        public int Run;
        public Vector3 From, To;

        // Концы на экране, в точках: первый левее или ниже
        public Vector2Int Start, End;
        public bool IsStartJoined, IsEndJoined;
        public bool IsUpright => Start.x == End.x;
    }

    public class Arrow {
        public int Run;
        public Vector2Int Position, Cell;
        public Vector2 Way;
    }

    private class Node {
        public int Run;
        public Vector2Int Position;
        public Arrow Arrow;

        // Подключён к прибору или уходит в пол
        public bool IsFixed;
        public readonly List<Edge> Edges = new();
        public bool IsEnd => Arrow != null || IsFixed;
    }

    private class Edge {
        public Node From, To;
        public bool IsUpright;
        public int Width;
        public readonly List<(BasementPipe Pipe, Vector3 From, Vector3 To)> Pieces = new();
        public int Run => From.Run;
        public int Across => IsUpright ? From.Position.x : From.Position.y;
        public int Low => Mathf.Min(GetAlong(From), GetAlong(To));
        public int High => Mathf.Max(GetAlong(From), GetAlong(To));
        private int GetAlong(Node node) => IsUpright ? node.Position.y : node.Position.x;
    }

    private readonly List<Node> _nodes = new();
    private readonly List<Edge> _edges = new();

    public List<Stroke> Strokes { get; } = new();
    public IEnumerable<Arrow> Arrows => _nodes.Where(n => n.Arrow != null).Select(n => n.Arrow);

    // Концы, у которых нет ни стрелки, ни прибора, стрелки без линии и сложенные вдвое линии. Такого быть не должно
    public int LostEnds => _nodes.Count(n => n.Edges.Count == 1 && !n.IsEnd) + _nodes.Count(n => n.Edges.Count == 0 && n.IsEnd) + _nodes.Count(IsFolded);

    // Сколько линий и стрелок всё ещё лежат на чужих
    public int Overlaps => _edges.Sum(e => _edges.Count(o => o.Run > e.Run && IsOver(e, o))) + _nodes.Where(n => n.Arrow != null).Sum(n => _edges.Count(e => e.Run != n.Run && IsOver(n, e)));

    // runs — трубы каждой сети
    public BasementPipeWays(IReadOnlyList<List<BasementPipe>> runs) {
        for (int i = 0; i < runs.Count; i++) {
            AddRun(runs[i], i);
        }

        CutTails();
        const int rounds = 3;
        for (int i = 0; i < rounds; i++) {
            Spread(true);
            Spread(false);
        }

        foreach (Node node in _nodes.Where(n => n.Arrow != null)) {
            node.Arrow.Position = node.Position;
        }

        AddStrokes();
    }

    public static Vector2Int GetPixel(Vector3 point) => Vector2Int.RoundToInt(new Vector2(point.x, point.y + point.z) * Size);

    public static int GetWidth(BasementPipe pipe) => Mathf.RoundToInt(BasementSpace.GetRadius(pipe.Kind, pipe.Thickness) * 2f * Size);

    private void AddRun(List<BasementPipe> pipes, int run) {
        Dictionary<Vector2Int, Node> nodes = new();
        List<(BasementPipe Pipe, Vector3 From, Vector3 To)> pieces = new();
        foreach (BasementPipe pipe in pipes) {
            for (int i = 0; i < pipe.Way.Length; i++) {
                Get(pipe.Way[i]);
                if (i > 0 && GetPixel(pipe.Way[i - 1]) != GetPixel(pipe.Way[i])) {
                    pieces.Add((pipe, pipe.Way[i - 1], pipe.Way[i]));
                }
            }

            AddEnd(pipe, pipe.Start, pipe.Way[0], pipe.Way[1]);
            AddEnd(pipe, pipe.End, pipe.Way[^1], pipe.Way[^2]);
        }

        _nodes.AddRange(nodes.Values);
        // Всё, что лежит на одной прямой, режется по всем узлам на ней: сложенная вдвое труба становится одной линией
        foreach (var line in pieces.GroupBy(p => GetPixel(p.From).x == GetPixel(p.To).x ? (IsUpright: true, Across: GetPixel(p.From).x) : (IsUpright: false, Across: GetPixel(p.From).y))) {
            bool isUpright = line.Key.IsUpright;
            int GetAlong(Vector2Int point) => isUpright ? point.y : point.x;
            List<Node> stops = nodes.Values.Where(n => (isUpright ? n.Position.x : n.Position.y) == line.Key.Across).OrderBy(n => GetAlong(n.Position)).ToList();
            for (int i = 1; i < stops.Count; i++) {
                int low = GetAlong(stops[i - 1].Position), high = GetAlong(stops[i].Position);
                Edge edge = new() { From = stops[i - 1], To = stops[i], IsUpright = isUpright };
                edge.Pieces.AddRange(line.Where(p => Mathf.Min(GetAlong(GetPixel(p.From)), GetAlong(GetPixel(p.To))) <= low && Mathf.Max(GetAlong(GetPixel(p.From)), GetAlong(GetPixel(p.To))) >= high));
                if (edge.Pieces.Count == 0) {
                    continue;
                }

                edge.Width = edge.Pieces.Max(p => GetWidth(p.Pipe));
                edge.From.Edges.Add(edge);
                edge.To.Edges.Add(edge);
                _edges.Add(edge);
            }
        }

        Node Get(Vector3 point) {
            Vector2Int position = GetPixel(point);
            if (!nodes.TryGetValue(position, out Node node)) {
                nodes[position] = node = new Node { Run = run, Position = position };
            }

            return node;
        }

        void AddEnd(BasementPipe pipe, PipeEnd end, Vector3 point, Vector3 next) {
            List<BasementPipe> others = pipes.Where(p => p != pipe && (p.Way[0] == point || p.Way[^1] == point)).ToList();
            // Там, где кончился подвал, труба идёт дальше в земле, а под потолком бывает, что в перекрытии
            bool isGoingOn = end == PipeEnd.Ceiling ? others.Any(p => p.IsBuried != pipe.IsBuried) : others.Count > 0;
            if (end == PipeEnd.Joint || isGoingOn) {
                return;
            }

            Node node = Get(point);
            if (end is PipeEnd.Device or PipeEnd.Floor) {
                node.IsFixed = true;
                return;
            }

            Vector3 way = end == PipeEnd.Ceiling ? Vector3.up : pipe.Kind.IsDrain() ? point - next : next - point;
            node.IsFixed |= end == PipeEnd.Wall;
            node.Arrow = new Arrow { Run = run, Way = new Vector2(way.x, way.y), Cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y)) };
        }
    }

    private void CutTails() {
        Queue<Node> tails = new(_nodes.Where(IsTail));
        while (tails.Count > 0) {
            Node node = tails.Dequeue();
            if (!IsTail(node)) {
                continue;
            }

            Edge edge = node.Edges[0];
            _edges.Remove(edge);
            edge.From.Edges.Remove(edge);
            edge.To.Edges.Remove(edge);
            tails.Enqueue(edge.From == node ? edge.To : edge.From);
        }

        _nodes.RemoveAll(n => n.Edges.Count == 0 && !n.IsEnd);

        static bool IsTail(Node node) => node.Edges.Count == 1 && !node.IsEnd;
    }

    // Подача и обратка одного стояка бывают в одном столбце экрана. Линия, легшая на чужую, отходит в сторону вместе со своей стрелкой
    private void Spread(bool isUpright) {
        HashSet<Edge> done = new();
        foreach (Edge first in _edges.Where(e => e.IsUpright == isUpright).ToList()) {
            if (!done.Add(first)) {
                continue;
            }

            List<Edge> line = new() { first };
            for (int i = 0; i < line.Count; i++) {
                line.AddRange(line[i].From.Edges.Concat(line[i].To.Edges).Where(e => e.IsUpright == isUpright && done.Add(e)));
            }

            List<Node> nodes = line.SelectMany(e => new[] { e.From, e.To }).Distinct().ToList();
            // Магистраль и то, что подключено к прибору или уходит из дома, стоят на месте
            if (nodes.Any(n => n.IsFixed) || line.Any(e => e.Pieces.Any(p => p.Pipe.Thickness == PipeThickness.Big))) {
                continue;
            }

            // Дальше самого большого сдвига никто не помешает
            HashSet<Edge> own = nodes.SelectMany(n => n.Edges).ToHashSet();
            HashSet<Node> ownNodes = nodes.ToHashSet();
            RectInt area = GetArea(own);
            List<Edge> others = _edges.Where(e => IsNear(e, area) && !own.Contains(e)).ToList();
            List<Node> ownArrows = nodes.Where(n => n.Arrow != null).ToList(), arrows = _nodes.Where(n => n.Arrow != null && !ownNodes.Contains(n) && area.Contains(n.Position)).ToList();
            Vector2Int step = isUpright ? Vector2Int.right : Vector2Int.up;
            float cost = GetCost();
            if (cost < OverlapCost) {
                continue;
            }

            int best = 0;
            for (int shift = -MaxShift; shift <= MaxShift; shift += ShiftStep) {
                Move(shift);
                // Кусок между двумя линиями не должен пропасть или лечь на соседний
                float shifted = shift == 0 || own.Any(e => e.IsUpright != isUpright && (e.High - e.Low < ShortestPiece || IsFolded(e.From) || IsFolded(e.To))) ? float.MaxValue : GetCost() + Mathf.Abs(shift) * ShiftCost;
                Move(-shift);
                if (shifted < cost - ShiftStep) {
                    (best, cost) = (shift, shifted);
                }
            }

            Move(best);

            void Move(int shift) => nodes.ForEach(n => n.Position += step * shift);

            float GetCost() {
                float sum = 0f;
                foreach (Edge edge in own) {
                    sum += others.Count(o => (o.Run != edge.Run || edge.IsUpright == isUpright) && IsOver(edge, o)) * OverlapCost + others.Count(o => o.Run != edge.Run && IsCrossing(edge, o)) * CrossingCost;
                }

                sum += arrows.Sum(n => own.Count(e => e.Run != n.Run && IsOver(n, e))) * OverlapCost;
                foreach (Node node in ownArrows) {
                    sum += others.Count(e => e.Run != node.Run && IsOver(node, e)) * OverlapCost;
                    sum += arrows.Count(n => Mathf.Abs(n.Position.x - node.Position.x) < ArrowAcross * 2 && Mathf.Abs(n.Position.y - node.Position.y) < ArrowAlong * 2) * OverlapCost;
                }

                return sum;
            }
        }
    }

    // Две линии уходят из узла в одну сторону: одна легла на другую
    private static bool IsFolded(Node node) {
        WireSides sides = WireSides.None;
        foreach (Edge edge in node.Edges) {
            Vector2Int way = (edge.From == node ? edge.To : edge.From).Position - node.Position;
            WireSides side = edge.IsUpright ? way.y > 0 ? WireSides.Up : WireSides.Down : way.x > 0 ? WireSides.Right : WireSides.Left;
            if ((sides & side) != 0) {
                return true;
            }

            sides |= side;
        }

        return false;
    }

    // Вместе с местом, куда линию ещё можно отвести
    private static RectInt GetArea(IEnumerable<Edge> edges) {
        const int margin = MaxShift + ArrowAlong * 2;
        List<Vector2Int> points = edges.SelectMany(e => new[] { e.From.Position, e.To.Position }).ToList();
        Vector2Int low = points.Aggregate(Vector2Int.Min) - Vector2Int.one * margin;
        return new RectInt(low, points.Aggregate(Vector2Int.Max) + Vector2Int.one * margin - low);
    }

    private static bool IsNear(Edge edge, RectInt area) => edge.IsUpright ? edge.Across >= area.xMin && edge.Across < area.xMax && edge.High >= area.yMin && edge.Low < area.yMax : edge.Across >= area.yMin && edge.Across < area.yMax && edge.High >= area.xMin && edge.Low < area.xMax;

    // Лежат друг на друге, а не пересекаются
    private static bool IsOver(Edge edge, Edge other) => edge.IsUpright == other.IsUpright && Mathf.Abs(edge.Across - other.Across) <= (edge.Width + other.Width) / 2 && edge.Low < other.High && edge.High > other.Low;

    private static bool IsOver(Node arrow, Edge edge) {
        Vector2Int far = edge.IsUpright ? new Vector2Int(edge.Width / 2, 0) : new Vector2Int(0, edge.Width / 2);
        Vector2Int low = Vector2Int.Min(edge.From.Position, edge.To.Position) - far, high = Vector2Int.Max(edge.From.Position, edge.To.Position) + far;
        return low.x < arrow.Position.x + ArrowAcross && high.x > arrow.Position.x - ArrowAcross && low.y < arrow.Position.y + ArrowAlong && high.y > arrow.Position.y - ArrowAlong;
    }

    private static bool IsCrossing(Edge edge, Edge other) => edge.IsUpright != other.IsUpright && edge.Low < other.Across && edge.High > other.Across && other.Low < edge.Across && other.High > edge.Across;

    private void AddStrokes() {
        foreach (Edge edge in _edges) {
            bool isForward = edge.IsUpright ? edge.From.Position.y <= edge.To.Position.y : edge.From.Position.x <= edge.To.Position.x;
            (Node start, Node end) = isForward ? (edge.From, edge.To) : (edge.To, edge.From);
            foreach ((BasementPipe pipe, Vector3 from, Vector3 to) in edge.Pieces) {
                Strokes.Add(new Stroke { Pipe = pipe, Run = edge.Run, From = from, To = to, Start = start.Position, End = end.Position, IsStartJoined = start.Edges.Count > 1, IsEndJoined = end.Edges.Count > 1 });
            }
        }
    }
}
