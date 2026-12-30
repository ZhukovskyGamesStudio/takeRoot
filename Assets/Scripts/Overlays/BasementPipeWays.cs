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

    // Просвет, меньше которого две параллельные линии сливаются
    private const int Gap = 4;

    // Точка лежит на трубе, если она не дальше этого от её середины
    private const float SamePlace = 0.02f;

    // Короче этого кусок между двумя поворотами не видно
    private const int ShortestPiece = 4;

    // Труба поднялась на столько и тут же пошла вниз: на рисунке это место занято коленом
    private const int BendSize = 12;

    // Линия закрыла другую; легла вплотную или под стрелку; пересеклась; сдвиг на точку
    private const float HideCost = 30f, OverlapCost = 10f, CrossingCost = 1.5f, ShiftCost = 0.05f;

    // Прямой кусок трубы и то, что от него видно
    public class Stroke {
        public BasementPipe Pipe;
        public int Run;
        public Vector3 From, To;

        // Концы на экране, в точках: первый левее или ниже
        public Vector2Int Start, End;

        // Номера узлов на концах, 0 — конец свободен. Сливаются только линии с общим узлом, и только возле него
        public int StartJoint, EndJoint, StartReach, EndReach;

        // Толщина, на которую конец заходит в узел: не шире поперечной трубы, иначе он торчит за поворотом
        public int StartInset, EndInset;

        // Номер прямой, на которой лежит кусок: прямая вся целиком ближе или дальше той, что её пересекает
        public int Line;
        public bool IsUpright => Start.x == End.x;
    }

    public class Arrow {
        public int Run;
        public Vector2Int Position, Cell;
        public Vector2 Way;
    }

    private class Node {
        public int Run, Index;
        public Vector2Int Position;
        public Arrow Arrow;

        // Подключён к прибору или уходит в пол
        public bool IsFixed;
        public readonly List<Edge> Edges = new();
        // На нарисованной трубе: линия не уходит с неё ни на точку
        public bool IsDrawn => Edges.Any(e => e.Pieces.Any(p => !p.Pipe.IsBuried));

        // Насколько стрелка выше конца линии
        public int Lift;
        public bool IsEnd => Arrow != null || IsFixed;
    }

    // Прямой кусок одной трубы. Stops — точки трубы на нём: концы и то, что к нему подключено
    private class Piece {
        public BasementPipe Pipe;
        public Vector3 From, To;
        public readonly List<int> Stops = new();
        public (bool IsUpright, int Across) Line => From.x == To.x ? (true, GetPixel(From).x) : (false, GetPixel(From).y);
        public int Low => Line.IsUpright ? Mathf.Min(GetPixel(From).y, GetPixel(To).y) : Mathf.Min(GetPixel(From).x, GetPixel(To).x);
        public int High => Line.IsUpright ? Mathf.Max(GetPixel(From).y, GetPixel(To).y) : Mathf.Max(GetPixel(From).x, GetPixel(To).x);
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
    public int LostEnds => _nodes.Count(n => n.Edges.Count == 1 && !n.IsEnd && !n.IsDrawn) + _nodes.Count(n => n.Edges.Count == 0 && n.IsEnd) + _nodes.Count(IsFolded);

    // Сколько линий всё ещё лежат на чужих и сколько стрелок
    public int OverLines => _edges.Sum(e => _edges.Count(o => o.Run > e.Run && IsOver(e, o)));
    public int OverArrows => _nodes.Where(n => n.Arrow != null).Sum(n => _edges.Count(e => e.Run != n.Run && IsOver(n, e)));

    // runs — трубы каждой сети
    public BasementPipeWays(IReadOnlyList<List<BasementPipe>> runs) {
        for (int i = 0; i < runs.Count; i++) {
            AddRun(runs[i].Where(p => !IsAfterLift(p, runs[i])).ToList(), i);
        }

        CutTails();
        LiftArrows();
        List<Edge> steps = AddSteps();
        const int rounds = 3;
        for (int i = 0; i < rounds; i++) {
            Spread(true);
            Spread(false);
        }

        RemoveSteps(steps);
        foreach (Node node in _nodes.Where(n => n.Arrow != null)) {
            node.Arrow.Position = node.Position + Vector2Int.up * node.Lift;
        }

        AddStrokes();
    }

    public static Vector2Int GetPixel(Vector3 point) => Vector2Int.RoundToInt(new Vector2(point.x, point.y + point.z) * Size);

    public static int GetWidth(BasementPipe pipe) => Mathf.RoundToInt(BasementSpace.GetRadius(pipe.Kind, pipe.Thickness) * 2f * Size);

    // Кабель поднялся из прибора прямо в потолок: его продолжение в перекрытии легло бы на экране петлёй на тот же прибор, стрелки у потолка достаточно
    private static bool IsAfterLift(BasementPipe pipe, List<BasementPipe> pipes) => pipe is { IsBuried: true, Start: PipeEnd.Ceiling, End: PipeEnd.Ceiling } && pipes.Any(p => p is { IsBuried: false, Start: PipeEnd.Device, End: PipeEnd.Ceiling } && p.Way.Length == 2 && (p.Way[1] == pipe.Way[0] || p.Way[1] == pipe.Way[^1]));

    // Узлы — настоящие стыки и повороты. Трубы соединяет только конец одной из них: поворот, прижатый к чужой трубе, — не стык
    private void AddRun(List<BasementPipe> pipes, int run) {
        List<Vector3> points = new();
        List<BasementPipe> owners = new();
        List<Piece> pieces = new();
        foreach (BasementPipe pipe in pipes) {
            for (int i = 0; i < pipe.Way.Length; i++) {
                int point = GetPoint(pipe, pipe.Way[i]);
                if (i > 0 && GetPoint(pipe, pipe.Way[i - 1]) is var last && last != point) {
                    pieces.Add(new Piece { Pipe = pipe, From = pipe.Way[i - 1], To = pipe.Way[i], Stops = { last, point } });
                }
            }
        }

        foreach (BasementPipe pipe in pipes) {
            foreach ((PipeEnd end, Vector3 point) in new[] { (pipe.Start, pipe.Way[0]), (pipe.End, pipe.Way[^1]) }) {
                foreach (Piece piece in pieces.Where(p => p.Pipe != pipe && IsOn(point, p))) {
                    // Не стык продолжается только встречным концом: под потолком труба уходит в перекрытие, у стены — в землю
                    if (end == PipeEnd.Joint || IsSame(point, piece.Pipe.Way[0]) || IsSame(point, piece.Pipe.Way[^1])) {
                        piece.Stops.Add(GetPoint(pipe, point));
                    }
                }
            }
        }

        int[] places = Enumerable.Range(0, points.Count).ToArray();
        List<List<Piece>> lines = pieces.Select(p => new List<Piece> { p }).ToList();
        // Сложенная вдвое труба — одна линия, и всё, что подключено к ней в одной точке экрана, подключено к одному узлу
        for (bool isChanged = true; isChanged;) {
            isChanged = false;
            foreach (List<Piece> line in lines) {
                foreach (var same in line.SelectMany(p => p.Stops).Select(i => places[i]).Distinct().GroupBy(i => GetPixel(points[i])).Where(g => g.Count() > 1).ToList()) {
                    HashSet<int> joined = same.ToHashSet();
                    int first = joined.Min();
                    for (int i = 0; i < places.Length; i++) {
                        places[i] = joined.Contains(places[i]) ? first : places[i];
                    }

                    isChanged = true;
                }
            }

            List<List<Piece>> merged = new();
            foreach (List<Piece> line in lines) {
                HashSet<int> own = line.SelectMany(p => p.Stops).Select(i => places[i]).ToHashSet();
                List<List<Piece>> next = merged.Where(m => m[0].Line == line[0].Line && m.Any(p => p.Stops.Any(i => own.Contains(places[i])))).ToList();
                next.ForEach(m => line.AddRange(m));
                merged.RemoveAll(next.Contains);
                merged.Add(line);
                isChanged |= next.Count > 0;
            }

            lines = merged;
        }

        Dictionary<int, Node> nodes = new();
        foreach (int place in places.Distinct()) {
            nodes[place] = new Node { Run = run, Index = _nodes.Count + 1, Position = GetPixel(points[place]) };
            _nodes.Add(nodes[place]);
        }

        foreach (List<Piece> line in lines.Where(l => l.Any(p => p.High > p.Low))) {
            bool isUpright = line[0].Line.IsUpright;
            int GetAlong(Node node) => isUpright ? node.Position.y : node.Position.x;
            List<Node> stops = line.SelectMany(p => p.Stops).Select(i => nodes[places[i]]).Distinct().OrderBy(GetAlong).ToList();
            for (int i = 1; i < stops.Count; i++) {
                Edge edge = new() { From = stops[i - 1], To = stops[i], IsUpright = isUpright };
                edge.Pieces.AddRange(line.Where(p => p.Low <= GetAlong(edge.From) && p.High >= GetAlong(edge.To)).Select(p => (p.Pipe, p.From, p.To)));
                if (edge.Pieces.Count == 0) {
                    continue;
                }

                edge.Width = edge.Pieces.Max(p => GetWidth(p.Pipe));
                edge.From.Edges.Add(edge);
                edge.To.Edges.Add(edge);
                _edges.Add(edge);
            }
        }

        foreach (BasementPipe pipe in pipes) {
            AddEnd(pipe, pipe.Start, pipe.Way[0], pipe.Way[1]);
            AddEnd(pipe, pipe.End, pipe.Way[^1], pipe.Way[^2]);
        }

        int GetPoint(BasementPipe pipe, Vector3 point) {
            int index = Enumerable.Range(0, points.Count).Where(i => owners[i] == pipe && IsSame(points[i], point)).DefaultIfEmpty(-1).First();
            if (index < 0) {
                index = points.Count;
                points.Add(point);
                owners.Add(pipe);
            }

            return index;
        }

        void AddEnd(BasementPipe pipe, PipeEnd end, Vector3 point, Vector3 next) {
            // Там, где кончился рисунок, труба идёт дальше в стене, в земле или в перекрытии
            if (end == PipeEnd.Joint || pipes.Any(p => p != pipe && (p.Way[0] == point || p.Way[^1] == point))) {
                return;
            }

            Node node = nodes[places[GetPoint(pipe, point)]];
            if (end is PipeEnd.Device or PipeEnd.Floor) {
                node.IsFixed = true;
                return;
            }

            // Стоки и обратка уходят из дома, остальное в него приходит
            bool isLeaving = pipe.Kind.IsDrain() || pipe.IsReturn || end == PipeEnd.Riser;
            Vector3 way = end == PipeEnd.Ceiling ? Vector3.up : isLeaving ? point - next : next - point;
            node.IsFixed |= end is PipeEnd.Wall or PipeEnd.Riser;
            node.Arrow = new Arrow { Run = run, Way = new Vector2(way.x, way.y), Cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y)) };
        }
    }

    private static bool IsSame(Vector3 point, Vector3 other) => (point - other).sqrMagnitude < SamePlace * SamePlace;

    private static bool IsOn(Vector3 point, Piece piece) {
        Vector3 low = Vector3.Min(piece.From, piece.To) - Vector3.one * SamePlace, high = Vector3.Max(piece.From, piece.To) + Vector3.one * SamePlace;
        return point.x > low.x && point.x < high.x && point.y > low.y && point.y < high.y && point.z > low.z && point.z < high.z;
    }

    // Стрелка под концом линии упирается в неё остриём. Если линия поворачивает сразу над ней, стрелка встаёт сверху
    private void LiftArrows() {
        foreach (Node node in _nodes.Where(n => n.Arrow is { Way: { y: > 0f } } && !n.IsFixed && n.Edges.Count == 1 && n.Edges[0].IsUpright)) {
            Edge edge = node.Edges[0];
            Node turn = edge.From == node ? edge.To : edge.From;
            int height = turn.Position.y - node.Position.y;
            int lift = turn.Edges.Max(e => e.Width) / 2 + ArrowAlong;
            if (height <= -lift || height > ArrowAlong * 2 || turn.Edges.Any(e => e != edge && e.IsUpright && Mathf.Max(e.From.Position.y, e.To.Position.y) > turn.Position.y)) {
                continue;
            }

            if (node.IsDrawn) {
                node.Lift = height + lift;
            } else {
                node.Position = turn.Position + Vector2Int.up * lift;
            }
        }
    }

    // Бледная линия, подключённая к нарисованной трубе, сама отойти не может: конец трубы стоит на месте. Между ними ставится ступенька, пока нулевая
    private List<Edge> AddSteps() {
        List<Edge> steps = new();
        int index = _nodes.Select(n => n.Index).DefaultIfEmpty(0).Max();
        foreach (Node node in _nodes.Where(n => n.IsDrawn && !n.IsEnd).ToList()) {
            foreach (Edge edge in node.Edges.Where(IsPale).ToList()) {
                Node free = new() { Run = node.Run, Index = ++index, Position = node.Position };
                Edge step = new() { From = node, To = free, IsUpright = !edge.IsUpright, Width = edge.Width };
                step.Pieces.AddRange(edge.Pieces);
                Reconnect(edge, node, free);
                node.Edges.Add(step);
                free.Edges.Add(step);
                _nodes.Add(free);
                _edges.Add(step);
                steps.Add(step);
            }
        }

        return steps;

        static bool IsPale(Edge edge) => edge.Pieces.All(p => p.Pipe.IsBuried);
    }

    private void RemoveSteps(List<Edge> steps) {
        foreach (Edge step in steps.Where(s => s.Low == s.High)) {
            step.From.Edges.Remove(step);
            step.To.Edges.Remove(step);
            foreach (Edge edge in step.To.Edges.ToList()) {
                Reconnect(edge, step.To, step.From);
            }

            _nodes.Remove(step.To);
            _edges.Remove(step);
        }
    }

    private static void Reconnect(Edge edge, Node from, Node to) {
        from.Edges.Remove(edge);
        to.Edges.Add(edge);
        if (edge.From == from) {
            edge.From = to;
        } else {
            edge.To = to;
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

        // Нарисованный конец остаётся, даже если ни с чем не соединён
        static bool IsTail(Node node) => node.Edges.Count == 1 && !node.IsEnd && (!node.IsDrawn || node.Edges[0].High - node.Edges[0].Low < (IsFold(node) ? BendSize : ShortestPiece));

        // Здесь ни одна труба не кончается: она развернулась и идёт обратно по себе же
        static bool IsFold(Node node) => node.Edges[0].Pieces.Select(p => p.Pipe).Distinct().Sum(p => (GetPixel(p.Way[0]) == node.Position ? 1 : 0) + (GetPixel(p.Way[^1]) == node.Position ? 1 : 0)) % 2 == 0;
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
            // Нарисованная труба, магистраль с ветками и то, что подключено к прибору или уходит из дома, стоят на месте
            if (nodes.Any(n => n.IsDrawn) || nodes.Any(n => n.IsFixed) || line.Any(e => e.Pieces.Any(p => p.Pipe.Thickness == PipeThickness.Big)) && nodes.Any(n => n.Edges.Count > 2)) {
                continue;
            }

            // Стрелка, стоящая прямо на линии, едет вместе с ней
            nodes.AddRange(nodes.SelectMany(n => n.Edges.Where(e => e.IsUpright != isUpright && e.High - e.Low <= ArrowAlong * 2).Select(e => e.From == n ? e.To : e.From)).Where(n => n.Arrow != null && n.Edges.Count == 1).Distinct().Except(nodes).ToList());
            // Дальше самого большого сдвига никто не помешает
            HashSet<Edge> own = nodes.SelectMany(n => n.Edges).ToHashSet();
            HashSet<Node> ownNodes = nodes.ToHashSet();
            RectInt area = GetArea(own);
            List<Edge> others = _edges.Where(e => IsNear(e, area) && !own.Contains(e)).ToList();
            List<Node> ownArrows = nodes.Where(n => n.Arrow != null).ToList(), arrows = _nodes.Where(n => n.Arrow != null && !ownNodes.Contains(n) && area.Contains(n.Position)).ToList();
            Vector2Int step = isUpright ? Vector2Int.right : Vector2Int.up;
            float cost = GetCost();
            List<(Node Arrow, Node Turn, int Side)> ends = own.Where(e => e.IsUpright != isUpright).SelectMany(e => new[] { (e.From, e.To), (e.To, e.From) }).Where(e => e.Item1.Arrow != null).Select(e => (e.Item1, e.Item2, GetSide(e.Item1, e.Item2))).ToList();
            if (cost < OverlapCost) {
                continue;
            }

            int best = 0;
            for (int shift = -MaxShift; shift <= MaxShift; shift += ShiftStep) {
                Move(shift);
                // Кусок между двумя линиями не должен пропасть или лечь на соседний
                float shifted = shift == 0 || own.Any(e => e.IsUpright != isUpright && (e.High - e.Low < ShortestPiece || IsFolded(e.From) || IsFolded(e.To))) || ends.Any(e => GetSide(e.Arrow, e.Turn) != e.Side) ? float.MaxValue : GetCost() + Mathf.Abs(shift) * ShiftCost;
                Move(-shift);
                if (shifted < cost - ShiftStep) {
                    (best, cost) = (shift, shifted);
                }
            }

            Move(best);

            // Линия не должна перескочить через свою стрелку
            int GetSide(Node arrow, Node turn) => System.Math.Sign(isUpright ? arrow.Position.x - turn.Position.x : arrow.Position.y - turn.Position.y);

            void Move(int shift) => nodes.ForEach(n => n.Position += step * shift);

            float GetCost() {
                float sum = 0f;
                foreach (Edge edge in own) {
                    sum += others.Where(o => (o.Run != edge.Run || edge.IsUpright == isUpright) && IsOver(edge, o)).Sum(o => IsOver(edge, o, 0) ? HideCost : OverlapCost) + others.Count(o => o.Run != edge.Run && IsCrossing(edge, o)) * CrossingCost;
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
        foreach (Edge edge in node.Edges.Where(e => e.Low != e.High)) {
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
    private static bool IsOver(Edge edge, Edge other, int gap = Gap) => edge.IsUpright == other.IsUpright && Mathf.Abs(edge.Across - other.Across) <= (edge.Width + other.Width) / 2 + gap && edge.Low < other.High && edge.High > other.Low;

    private static bool IsOver(Node arrow, Edge edge) {
        Vector2Int far = edge.IsUpright ? new Vector2Int(edge.Width / 2, 0) : new Vector2Int(0, edge.Width / 2);
        Vector2Int low = Vector2Int.Min(edge.From.Position, edge.To.Position) - far, high = Vector2Int.Max(edge.From.Position, edge.To.Position) + far;
        return low.x < arrow.Position.x + ArrowAcross && high.x > arrow.Position.x - ArrowAcross && low.y < arrow.Position.y + ArrowAlong && high.y > arrow.Position.y - ArrowAlong;
    }

    private static bool IsCrossing(Edge edge, Edge other) => edge.IsUpright != other.IsUpright && edge.Low < other.Across && edge.High > other.Across && other.Low < edge.Across && other.High > edge.Across;

    private void AddStrokes() {
        Dictionary<Edge, int> lines = new();
        foreach (Edge first in _edges.Where(e => !lines.ContainsKey(e))) {
            int number = lines.Count + 1;
            lines[first] = number;
            Queue<Edge> next = new(new[] { first });
            while (next.Count > 0) {
                Edge edge = next.Dequeue();
                foreach (Edge other in edge.From.Edges.Concat(edge.To.Edges).Where(e => e.IsUpright == first.IsUpright)) {
                    if (lines.TryAdd(other, number)) {
                        next.Enqueue(other);
                    }
                }
            }
        }

        foreach (Edge edge in _edges) {
            bool isForward = edge.IsUpright ? edge.From.Position.y <= edge.To.Position.y : edge.From.Position.x <= edge.To.Position.x;
            (Node start, Node end) = isForward ? (edge.From, edge.To) : (edge.To, edge.From);
            foreach ((BasementPipe pipe, Vector3 from, Vector3 to) in edge.Pieces) {
                Strokes.Add(new Stroke { Pipe = pipe, Run = edge.Run, From = from, To = to, Start = start.Position, End = end.Position, StartJoint = GetJoint(start), EndJoint = GetJoint(end), StartReach = GetReach(start), EndReach = GetReach(end), StartInset = GetInset(start, pipe, edge), EndInset = GetInset(end, pipe, edge), Line = lines[edge] });
            }
        }

        static int GetJoint(Node node) => node.Edges.Count > 1 ? node.Index : 0;
        static int GetInset(Node node, BasementPipe pipe, Edge edge) => Mathf.Min(GetWidth(pipe), node.Edges.Where(e => e.IsUpright != edge.IsUpright).Select(e => e.Width).DefaultIfEmpty(GetWidth(pipe)).Max());
        static int GetReach(Node node) => node.Edges.Max(e => e.Width) / 2 + 1;
    }
}
