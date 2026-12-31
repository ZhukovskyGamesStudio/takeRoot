using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;

// Подземные сети улицы для любой линзы: линии штрихами, а на них колодцы, камеры и будки. Живое цветное, без сети серое, у перекрытого виден вентиль.
// Всё разложено по квадратам: в каждом одна сетка, она собирается заново, только когда в квадрате что-то открылось или отключилось
public class StreetNetworks {
    private const int Order = 1012, IconOrder = 1016, Square = 32;
    private const int Thickness = 3, TrunkThickness = 5;

    // Штрих и пропуск такой длины, в клетках
    private const float Dash = 14f / 32f;

    // Подача отопления левее и выше середины, обратка правее и ниже, на столько же, как в домах
    private static readonly Vector2 PairShift = new(-5f / 32f, 5f / 32f);

    // Издали значки вдвое крупнее, иначе их не разобрать
    private const int FarIconScale = 2;

    // Какой вид шкафа в будке — силовой трансформатор, а какой — щит, из которого выходят линии к домам
    private const int PowerView = 1, BoardView = 0;

    // Кабели в будке лежат на таком расстоянии друг от друга
    private const float BoothStep = 8f / 32f;

    // Клеммы внизу значка щита: на таком расстоянии друг от друга и вместе не шире этого
    private const float TerminalStep = 5f / 32f, TerminalsWidth = 12f / 32f;

    // Издали тонкая линия попадает то в один пиксель экрана, то в два, поэтому там все толще
    private const int FarThickness = 6, FarTrunkThickness = 8;

    // Внутри трансформаторной будки кабель под полом
    private const float HiddenAlpha = 0.45f;

    // Опоры высоковольтных линий: на такой высоте над ними висят провода
    private static readonly Dictionary<NetworkKind, float> WireHeights = new() { { NetworkKind.LowVoltage, 15f }, { NetworkKind.MidVoltage, 16f }, { NetworkKind.HighVoltage, 25f } };

    private enum PieceState : byte {
        Hidden,
        Dead,
        Live
    }

    private class Piece {
        public NetworkLine Line;
        public Vector2Int Cell;

        // Кусок под самим домом виден вместе с комнатами, а не с улицей
        public RectInt? House;

        // Один штрих, на изгибе из двух частей
        public List<Vector2> Points;
        public bool IsReturn, IsHidden;
        public PieceState State;
    }

    private class Icon {
        public NetworkNode Node;
        public Vector2Int Cell;
        public Sprite Open;
        public SpriteRenderer Renderer;
        public Vector2 Place;
    }

    private class SquareView : ILensView {
        private readonly StreetNetworks _networks;

        public readonly List<Piece> Pieces = new();
        public readonly List<Icon> Icons = new();
        private MeshRenderer _lines;
        private bool _isFar;

        public RectInt Area { get; }

        public SquareView(StreetNetworks networks, RectInt area) {
            _networks = networks;
            Area = area;
        }

        public void Refresh() {
            bool isFar = _networks._isFar(), isChanged = isFar != _isFar;
            _isFar = isFar;
            foreach (Piece piece in Pieces) {
                PieceState state = !_networks._isShown(piece.Cell, piece.House) ? PieceState.Hidden : _networks._utilities.Flow.IsLive(piece.Line) ? PieceState.Live : PieceState.Dead;
                isChanged |= state != piece.State;
                piece.State = state;
            }

            if (isChanged) {
                Rebuild();
            }

            foreach (Icon icon in Icons) {
                _networks.RefreshIcon(icon);
            }
        }

        private void Rebuild() {
            if (_lines != null) {
                Object.Destroy(_lines.GetComponent<MeshFilter>().sharedMesh);
                Object.Destroy(_lines.gameObject);
                _lines = null;
            }

            PixelLine lines = new();
            foreach (Piece piece in Pieces.Where(p => p.State != PieceState.Hidden)) {
                _networks.Draw(lines, piece);
            }

            if (Pieces.Any(p => p.State != PieceState.Hidden)) {
                _lines = lines.Create("StreetNetworks", _networks._root, _networks._config.Material, Order);
            }
        }
    }

    private readonly NetworksLensConfig _config;
    private readonly DistrictUtilities _utilities;
    private readonly HashSet<NetworkKind> _kinds;
    private readonly RectInt _map;
    private readonly Transform _root;
    private readonly Func<Vector2Int, RectInt?, bool> _isShown;
    private readonly Func<bool> _isFar;
    private readonly Dictionary<Vector2Int, SquareView> _squares = new();

    public IEnumerable<ILensView> Views => _squares.Values;

    public StreetNetworks(NetworksLensConfig config, DistrictUtilities utilities, IEnumerable<NetworkKind> kinds, RectInt map, Transform root, Func<Vector2Int, RectInt?, bool> isShown, Func<bool> isFar) {
        _config = config;
        _utilities = utilities;
        _kinds = kinds.ToHashSet();
        _map = map;
        _root = root;
        _isShown = isShown;
        _isFar = isFar;
        HashSet<NetworkNode> nodes = new();
        // Воздушные провода рисуются там, где висят, вместе с провисанием
        foreach (NetworkLine line in utilities.Networks.Lines.Where(l => _kinds.Contains(l.Kind))) {
            nodes.Add(line.From);
            nodes.Add(line.To);
            if (!line.IsOverhead) {
                AddLine(line);
            }
        }

        foreach (NetworkNode node in nodes) {
            AddIcon(node);
            if (IsBooth(node)) {
                AddBoard(node);
            }
        }
    }

    // Какой линии сети принадлежит провод, который висит на столбах. null — обычная линия вдоль частных домов
    public static NetworkLine FindOverhead(DistrictNetworks networks, StreetLine wire) {
        const float maxDistance = 6f;
        Vector2 middle = wire.GetPoint(wire.Part / 2f);
        return networks.Lines.Where(l => l.IsOverhead && WireHeights.ContainsKey(l.Kind))
            .Select(l => (line: l, distance: GetDistance(l.From.Position, l.To.Position, middle + Vector2.down * WireHeights[l.Kind])))
            .Where(l => l.distance < maxDistance).OrderBy(l => l.distance).Select(l => l.line).FirstOrDefault();
    }

    private void AddLine(NetworkLine line) {
        List<Vector2> points = AddEndsInBooth(line);
        StopAtGround(points, line.To, points.Count - 2, points.Count - 1);
        StopAtGround(points, line.From, 1, 0);
        if (line.Kind == NetworkKind.Heat) {
            AddDashes(line, ShiftAside(points, PairShift), false);
            AddDashes(line, ShiftAside(points, -PairShift), true);
        } else {
            AddDashes(line, points, false);
        }
    }

    // Дальше линия под домом. Снаружи её последний штрих лёг бы на цоколь или на шкаф ввода, который стоит у стены
    private static void StopAtGround(List<Vector2> points, NetworkNode node, int before, int last) {
        const float toGround = 0.5f, toBoardFoot = 1.6f, straight = 0.1f;
        if (node.House is not { } house || IsBooth(node)) {
            return;
        }

        Vector2 end = points[last];
        Vector2Int cell = Vector2Int.RoundToInt(end) - house.Position;
        bool isOnFacade = house.Plan.IsInside(cell) && !house.Plan.IsInside(cell + Vector2Int.down);
        bool isBehindBoard = house.Plan.WallItems.Any(i => i.Type == WallItemType.MainBoard && i.Position.y == cell.y && cell.x >= i.Position.x && cell.x < i.Position.x + WallItemShapes.Get(i.Type).Width);
        float cut = isBehindBoard ? toBoardFoot : toGround;
        if (isOnFacade && Mathf.Abs(points[before].x - end.x) < straight && end.y - points[before].y > cut + Dash) {
            points[last] = end + Vector2.down * cut;
        }
    }

    // Линия с обоих концов и на каждом крутом повороте лежит штрихом, а не пропуском
    private void AddDashes(NetworkLine line, List<Vector2> points, bool isReturn) {
        const float sharp = 0.7f;
        int first = 0;
        for (int i = 1; i < points.Count; i++) {
            if (i == points.Count - 1 || Vector2.Dot((points[i] - points[i - 1]).normalized, (points[i + 1] - points[i]).normalized) < sharp) {
                AddStraight(line, points.GetRange(first, i - first + 1), isReturn);
                first = i;
            }
        }
    }

    // Штрихи чуть короче или длиннее, чтобы кусок и начинался, и кончался штрихом
    private void AddStraight(NetworkLine line, List<Vector2> points, bool isReturn) {
        float length = CityCurve.GetLength(points);
        if (length <= 0f) {
            return;
        }

        int count = Mathf.Max(0, Mathf.RoundToInt((length / Dash - 1f) / 2f));
        float dash = length / (2 * count + 1);
        for (int i = 0; i <= count; i++) {
            float start = 2 * i * dash, end = start + dash;
            Vector2Int cell = Vector2Int.RoundToInt(CityCurve.GetPoint(points, (start + end) / 2f).point);
            if (_map.Contains(cell)) {
                PlacedHouse house = new[] { line.To.House, line.From.House }.FirstOrDefault(h => h?.Area.Contains(cell) == true);
                bool isHidden = house?.Plan.Scheme == HouseScheme.Transformer;
                GetSquare(cell).Pieces.Add(new Piece { Line = line, Cell = cell, House = house?.Area, Points = Cut(points, start, end), IsReturn = isReturn, IsHidden = isHidden });
            }
        }
    }

    // Весь путь, сдвинутый вбок: на поворотах обе трубы сходятся углом, а концы встают туда же, где трубы в доме
    private static List<Vector2> ShiftAside(List<Vector2> points, Vector2 shift) {
        const float sharpest = 0.3f;
        List<Vector2> line = points.Where((p, i) => i == 0 || (p - points[i - 1]).sqrMagnitude > 0.0001f).ToList(), moved = new();
        if (line.Count < 2) {
            return points;
        }

        float aside = Mathf.Abs(shift.x);
        List<Vector2> ways = Enumerable.Range(1, line.Count - 1).Select(i => (line[i] - line[i - 1]).normalized).ToList();
        List<Vector2> normals = ways.Select(w => Vector2.Dot(Vector2.Perpendicular(w), shift) >= 0f ? Vector2.Perpendicular(w) : -Vector2.Perpendicular(w)).ToList();
        moved.Add(line[0] + normals[0] * aside + ways[0] * Vector2.Dot(ways[0], shift));
        for (int i = 1; i < line.Count - 1; i++) {
            float turn = 1f + Vector2.Dot(normals[i - 1], normals[i]);
            if (turn < sharpest) {
                moved.Add(line[i] + normals[i - 1] * aside);
                moved.Add(line[i] + normals[i] * aside);
            } else {
                moved.Add(line[i] + (normals[i - 1] + normals[i]) * (aside / turn));
            }
        }

        moved.Add(line[^1] + normals[^1] * aside + ways[^1] * Vector2.Dot(ways[^1], shift));
        return moved;
    }

    // Кабель не обрывается у стены трансформаторной будки. 10 кВ идут под полом к трансформатору, от него ток приходит в щит,
    // а из щита расходятся все остальные линии, каждая по своей дорожке
    private List<Vector2> AddEndsInBooth(NetworkLine line) {
        List<Vector2> points = line.Points.ToList();
        if (IsBooth(line.To)) {
            points.AddRange(GetWayInside(line, line.To.House, points[^1]));
        }

        if (IsBooth(line.From)) {
            points.InsertRange(0, GetWayInside(line, line.From.House, points[0]).AsEnumerable().Reverse());
        }

        return points;
    }

    private static bool IsBooth(NetworkNode node) => node.Type == NetworkNodeType.Transformer && node.House?.Plan.Scheme == HouseScheme.Transformer;

    private static FurniturePlan FindCabinet(PlacedHouse house, int view) => house.Plan.Furniture.FirstOrDefault(f => f.Type == FurnitureType.TransformerCabinet && f.View == view);

    private static Vector2 GetMiddle(PlacedHouse house, FurniturePlan cabinet) => house.Position + cabinet.Footprint.center - Vector2.one / 2f;

    private List<Vector2> GetWayInside(NetworkLine line, PlacedHouse house, Vector2 wall) {
        FurniturePlan cabinet = FindCabinet(house, line.Kind == NetworkKind.MidVoltage ? PowerView : BoardView);
        if (cabinet == null) {
            return new List<Vector2>();
        }

        Vector2 middle = GetMiddle(house, cabinet);
        bool isAbove = wall.y > middle.y;
        List<NetworkLine> beside = _utilities.Networks.Lines.Where(l => !l.IsOverhead && (l.From.House == house || l.To.House == house) && l.Kind == NetworkKind.MidVoltage == (line.Kind == NetworkKind.MidVoltage))
            .Where(l => l.Kind == NetworkKind.MidVoltage || GetWall(l).y > middle.y == isAbove).OrderBy(l => GetWall(l).x).ToList();
        float place = beside.IndexOf(line) - (beside.Count - 1) / 2f, aside = place * BoothStep;
        Vector2 end = new(middle.x + aside, middle.y);
        if (line.Kind != NetworkKind.MidVoltage) {
            // Значок щита и сама линия нарисованы со своим сдвигом, а выходит она точно из клеммы или из верха значка
            NetworkNode node = line.From.House == house ? line.From : line.To;
            float step = Mathf.Min(TerminalStep, TerminalsWidth / Mathf.Max(1, beside.Count - 1));
            end = middle + _config.Styles[node.Kind].Shift - _config.Styles[line.Kind].Shift + new Vector2(place * step, isAbove ? _config.Board.bounds.max.y : _config.Board.bounds.min.y);
        }

        Vector2 pass = new(end.x, house.Position.y + cabinet.Footprint.yMin - 2 + aside);
        bool isFromSide = wall.x <= house.Area.xMin || wall.x >= house.Area.xMax - 1;
        return !isFromSide && wall.y < end.y ? new List<Vector2> { new(wall.x, pass.y), pass, end } : new List<Vector2> { new(end.x, wall.y), end };

        Vector2 GetWall(NetworkLine l) => l.From.House == house ? l.Points[0] : l.Points[^1];
    }

    // Перемычка между трансформатором и щитом, у щита свой значок
    private void AddBoard(NetworkNode node) {
        FurniturePlan power = FindCabinet(node.House, PowerView), board = FindCabinet(node.House, BoardView);
        NetworkLine line = _utilities.Networks.Lines.FirstOrDefault(l => l.From == node && l.Kind == NetworkKind.LowVoltage);
        if (power == null || board == null || line == null || !_kinds.Contains(NetworkKind.LowVoltage)) {
            return;
        }

        Vector2 from = GetMiddle(node.House, power), to = GetMiddle(node.House, board);
        AddDashes(line, new List<Vector2> { from, to }, false);
        AddIcon(node, _config.Board, to);
    }

    private static List<Vector2> Cut(List<Vector2> line, float start, float end) {
        List<Vector2> points = new() { CityCurve.GetPoint(line, start).point };
        float along = 0f;
        for (int i = 1; i < line.Count; i++) {
            along += Vector2.Distance(line[i - 1], line[i]);
            if (along > start && along < end) {
                points.Add(line[i]);
            }
        }

        points.Add(CityCurve.GetPoint(line, end).point);
        return points;
    }

    private void Draw(PixelLine lines, Piece piece) {
        NetworkStyle style = _config.Styles[piece.Line.Kind];
        int thickness = _isFar() ? piece.Line.IsTrunk ? FarTrunkThickness : FarThickness : piece.Line.IsTrunk ? TrunkThickness : Thickness;
        // Горячая у домов идёт рядом с холодной, а у линии толщина отсчитывается от угла
        Vector2 shift = style.Shift - Vector2.one * (thickness / 2 / 32f);
        Color color = piece.State != PieceState.Live ? _config.Dead : piece.IsReturn ? _config.HeatReturn : style.Color;
        color.a *= piece.IsHidden ? HiddenAlpha : 1f;
        for (int i = 1; i < piece.Points.Count; i++) {
            lines.Add(piece.Points[i - 1] + shift, piece.Points[i] + shift, 0f, color, thickness);
        }
    }

    private void AddIcon(NetworkNode node) {
        if (_config.StreetIcons.TryGetValue(node.Type, out Sprite sprite)) {
            AddIcon(node, sprite, node.Position);
        }
    }

    private void AddIcon(NetworkNode node, Sprite sprite, Vector2 position) {
        Vector2Int cell = Vector2Int.RoundToInt(position);
        if (!_map.Contains(cell)) {
            return;
        }

        SpriteRenderer icon = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        icon.transform.SetParent(_root, false);
        icon.transform.position = position + _config.Styles[node.Kind].Shift;
        icon.sharedMaterial = _config.Material;
        icon.sortingOrder = IconOrder;
        icon.enabled = false;
        GetSquare(cell).Icons.Add(new Icon { Node = node, Cell = cell, Open = sprite, Renderer = icon, Place = icon.transform.position });
    }

    private void RefreshIcon(Icon icon) {
        // Своя будка или тепловой пункт прячутся под крышей, но узел линзе нужен и снаружи
        icon.Renderer.enabled = _isShown(icon.Cell, null);
        bool isClosed = _kinds.Any(k => !_utilities.Flow.IsOpen(icon.Node, k));
        bool isLive = _utilities.Flow.IsLive(icon.Node, icon.Node.Kind) || _kinds.Any(k => _utilities.Flow.IsLive(icon.Node, k));
        icon.Renderer.sprite = isClosed ? _config.Closed : icon.Open;
        int scale = _isFar() ? FarIconScale : 1;
        icon.Renderer.transform.localScale = new Vector3(scale, scale, 1f);
        icon.Renderer.transform.position = icon.Place - (Vector2)icon.Renderer.sprite.bounds.center * (scale - 1);
        icon.Renderer.color = isLive || isClosed ? Color.white : _config.Dead;
    }

    private SquareView GetSquare(Vector2Int cell) {
        Vector2Int square = Vector2Int.FloorToInt((Vector2)cell / Square);
        if (!_squares.TryGetValue(square, out SquareView view)) {
            _squares[square] = view = new SquareView(this, new RectInt(square * Square, Vector2Int.one * Square));
        }

        return view;
    }

    private static float GetDistance(Vector2 from, Vector2 to, Vector2 point) {
        Vector2 along = to - from;
        float part = Mathf.Clamp01(Vector2.Dot(point - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
        return (from + along * part - point).magnitude;
    }
}
