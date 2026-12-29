using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;

// Подземные сети улицы для любой линзы: линии штрихами, а на них колодцы, камеры и будки. Живое цветное, без сети серое, у перекрытого виден вентиль.
// Всё разложено по квадратам: в каждом одна сетка, она собирается заново, только когда в квадрате что-то открылось или отключилось
public class StreetNetworks {
    private const int Order = 1012, IconOrder = 1015, Square = 32;
    private const int Thickness = 3, TrunkThickness = 5;

    // Штрих и пропуск такой длины, в клетках
    private const float Dash = 14f / 32f;

    // Подача и обратка отопления, каждая в свою сторону от середины, в пикселях
    private const float PairShift = 4f;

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
        public PieceState State;
    }

    private class Icon {
        public NetworkNode Node;
        public Vector2Int Cell;
        public Sprite Open;
        public SpriteRenderer Renderer;
    }

    private class SquareView : ILensView {
        private readonly StreetNetworks _networks;

        public readonly List<Piece> Pieces = new();
        public readonly List<Icon> Icons = new();
        private MeshRenderer _lines;

        public RectInt Area { get; }

        public SquareView(StreetNetworks networks, RectInt area) {
            _networks = networks;
            Area = area;
        }

        public void Refresh() {
            bool isChanged = false;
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
    private readonly Dictionary<Vector2Int, SquareView> _squares = new();

    public IEnumerable<ILensView> Views => _squares.Values;

    public StreetNetworks(NetworksLensConfig config, DistrictUtilities utilities, IEnumerable<NetworkKind> kinds, RectInt map, Transform root, Func<Vector2Int, RectInt?, bool> isShown) {
        _config = config;
        _utilities = utilities;
        _kinds = kinds.ToHashSet();
        _map = map;
        _root = root;
        _isShown = isShown;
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
        float length = CityCurve.GetLength(line.Points);
        for (float start = 0f; start < length; start += 2f * Dash) {
            float end = Mathf.Min(start + Dash, length);
            Vector2Int cell = Vector2Int.RoundToInt(CityCurve.GetPoint(line.Points, (start + end) / 2f).point);
            if (_map.Contains(cell)) {
                bool isInHouse = line.To.House?.Area.Contains(cell) == true || line.From.House?.Area.Contains(cell) == true;
                RectInt? house = isInHouse ? (line.To.House?.Area.Contains(cell) == true ? line.To.House : line.From.House).Area : null;
                GetSquare(cell).Pieces.Add(new Piece { Line = line, Cell = cell, House = house, Points = Cut(line.Points, start, end) });
            }
        }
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
        bool isLive = piece.State == PieceState.Live;
        int thickness = piece.Line.IsTrunk ? TrunkThickness : Thickness;
        // Горячая у домов идёт рядом с холодной, а у линии толщина отсчитывается от угла
        Vector2 shift = style.Shift - Vector2.one * (thickness / 2 / 32f);
        for (int i = 1; i < piece.Points.Count; i++) {
            Vector2 from = piece.Points[i - 1] + shift, to = piece.Points[i] + shift;
            if (piece.Line.Kind != NetworkKind.Heat) {
                lines.Add(from, to, 0f, isLive ? style.Color : _config.Dead, thickness);
                continue;
            }

            Vector2 aside = Vector2.Perpendicular((to - from).normalized) * (PairShift / 32f);
            lines.Add(from + aside, to + aside, 0f, isLive ? style.Color : _config.Dead, thickness);
            lines.Add(from - aside, to - aside, 0f, isLive ? _config.HeatReturn : _config.Dead, thickness);
        }
    }

    private void AddIcon(NetworkNode node) {
        Vector2Int cell = Vector2Int.RoundToInt(node.Position);
        if (!_config.StreetIcons.TryGetValue(node.Type, out Sprite sprite) || !_map.Contains(cell)) {
            return;
        }

        SpriteRenderer icon = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        icon.transform.SetParent(_root, false);
        icon.transform.position = node.Position + _config.Styles[node.Kind].Shift;
        icon.sharedMaterial = _config.Material;
        icon.sortingOrder = IconOrder;
        icon.enabled = false;
        GetSquare(cell).Icons.Add(new Icon { Node = node, Cell = cell, Open = sprite, Renderer = icon });
    }

    private void RefreshIcon(Icon icon) {
        // Своя будка или тепловой пункт прячутся под крышей, но узел линзе нужен и снаружи
        icon.Renderer.enabled = _isShown(icon.Cell, null);
        bool isClosed = _kinds.Any(k => !_utilities.Flow.IsOpen(icon.Node, k));
        bool isLive = _utilities.Flow.IsLive(icon.Node, icon.Node.Kind) || _kinds.Any(k => _utilities.Flow.IsLive(icon.Node, k));
        icon.Renderer.sprite = isClosed ? _config.Closed : icon.Open;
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
