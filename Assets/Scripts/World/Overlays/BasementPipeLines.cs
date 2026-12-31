using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Рисует трубы подвала их настоящей толщиной, в тонах рисунка трубы. Что ближе к зрителю, то закрывает дальнее,
// а трубы одной сети на стыке сливаются
public class BasementPipeLines {
    private const int Size = BasementPipeWays.Size;

    // Кусками такой длины труба появляется вместе с комнатами
    private const int Square = 8;

    // Доли цвета сети: обводка, блик, середина, тень
    private static readonly Color[] Tones = { new Color32(74, 79, 86, 255), Color.white, new Color32(223, 227, 231, 255), new Color32(169, 175, 182, 255) };

    private struct Pixel {
        public float Depth;
        public int Run, Tone;
        public Vector2Int Cell;

        // Номер прямой и узла, возле которого точка: разные прямые сливаются только в общем узле, на какой бы глубине ни шли сами трубы
        public int Line, Joint;
    }

    // Точки одного цвета: из какой они сети, под землёй ли, какого тона и в какой клетке пола
    public class Part {
        public int Run;
        public bool IsBuried;
        public Color Tone;
        public Vector2Int Cell;
        public PixelLine Line;
    }

    private readonly HousePlan _plan;

    // Какая из двух пересёкшихся прямых ближе к зрителю: решается один раз на всё пересечение
    private readonly Dictionary<(int, int), bool> _isNearer = new();
    private readonly Dictionary<Vector2Int, Pixel> _pixels = new(), _buried = new();
    private readonly Dictionary<Vector2Int, Vector2Int> _inside = new();

    public BasementPipeLines(HousePlan plan) {
        _plan = plan;
    }

    // offset — где на карте стоит этаж
    // У куска в земле за стеной подвала клетка ближайшей комнаты: видно его вместе с ней
    public IEnumerable<Part> Create(Vector2Int offset) {
        Dictionary<Vector2Int, int> rooms = new();
        for (int i = 0; i < _plan.Rooms.Count; i++) {
            foreach (Vector2Int cell in _plan.Rooms[i].Cells) {
                rooms[cell] = i;
            }
        }

        foreach (Dictionary<Vector2Int, Pixel> pixels in new[] { _buried, _pixels }) {
            foreach (var part in pixels.GroupBy(p => (p.Value.Run, p.Value.Tone, Room: rooms.GetValueOrDefault(p.Value.Cell, -1), Square: Vector2Int.FloorToInt((Vector2)p.Value.Cell / Square)))) {
                PixelLine line = new();
                line.AddPixels(part.Select(p => p.Key + offset * Size));
                yield return new Part { Run = part.Key.Run, IsBuried = pixels == _buried, Tone = Tones[part.Key.Tone], Cell = part.First().Value.Cell + offset, Line = line };
            }
        }
    }

    public void Add(BasementPipeWays.Stroke stroke) {
        Vector3 from = stroke.From, to = stroke.To;
        bool isUpright = stroke.IsUpright;
        int width = BasementPipeWays.GetWidth(stroke.Pipe);
        Vector2Int along = isUpright ? Vector2Int.up : Vector2Int.right, across = Vector2Int.one - along;
        int before = width / 2, after = width - before;
        // На повороте и стыке труба заходит в узел
        Vector2Int low = stroke.Start - across * before - along * (stroke.StartJoint > 0 ? stroke.StartInset / 2 : 0), high = stroke.End + across * after + along * (stroke.EndJoint > 0 ? stroke.EndInset - stroke.EndInset / 2 : 0);
        // Горизонтальная труба, уходящая вглубь: чем выше точка на экране, тем она дальше
        bool isGoingDeep = from.y != to.y;
        Dictionary<Vector2Int, Pixel> pixels = stroke.Pipe.IsBuried ? _buried : _pixels;
        for (int y = low.y; y < high.y; y++) {
            float screen = (float)y / Size;
            float place = isGoingDeep ? Mathf.Clamp(screen - from.z, Mathf.Min(from.y, to.y), Mathf.Max(from.y, to.y)) : from.y;
            float height = isGoingDeep ? from.z : Mathf.Clamp(screen - from.y, Mathf.Min(from.z, to.z), Mathf.Max(from.z, to.z));
            for (int x = low.x; x < high.x; x++) {
                int side = isUpright ? x - low.x : high.y - 1 - y, passed = isUpright ? y : x;
                Pixel pixel = new() { Depth = height - place, Run = stroke.Run, Line = stroke.Line, Tone = side == 0 || side == width - 1 ? 0 : side == 1 ? 1 : side == width - 2 ? 3 : 2 };
                int toStart = passed - (isUpright ? stroke.Start.y : stroke.Start.x), toEnd = (isUpright ? stroke.End.y : stroke.End.x) - passed;
                pixel.Joint = toStart < toEnd ? toStart <= stroke.StartReach ? stroke.StartJoint : 0 : toEnd <= stroke.EndReach ? stroke.EndJoint : 0;
                pixel.Cell = GetInside(new Vector2Int(Mathf.RoundToInt(Mathf.Clamp((float)x / Size, Mathf.Min(from.x, to.x), Mathf.Max(from.x, to.x))), Mathf.RoundToInt(place)));
                Put(pixels, new Vector2Int(x, y), pixel);
            }
        }
    }

    // Ближайшая клетка подвала
    public Vector2Int GetInside(Vector2Int cell) {
        if (_plan.IsInside(cell)) {
            return cell;
        }

        if (!_inside.TryGetValue(cell, out Vector2Int near)) {
            _inside[cell] = near = _plan.Walls.Where(_plan.IsInside).OrderBy(w => (w - cell).sqrMagnitude).DefaultIfEmpty(cell).First();
        }

        return near;
    }

    private void Put(Dictionary<Vector2Int, Pixel> pixels, Vector2Int position, Pixel pixel) {
        if (pixels.TryGetValue(position, out Pixel old)) {
            bool isJoined = (old.Line == pixel.Line || old.Joint > 0 && old.Joint == pixel.Joint) && old.Tone == 0 != (pixel.Tone == 0);
            if (isJoined ? pixel.Tone == 0 : IsNearer(old, pixel)) {
                return;
            }
        }

        pixels[position] = pixel;
    }

    private bool IsNearer(Pixel old, Pixel pixel) {
        if (old.Line == pixel.Line) {
            return old.Depth > pixel.Depth;
        }

        if (!_isNearer.TryGetValue((old.Line, pixel.Line), out bool isNearer)) {
            isNearer = old.Depth > pixel.Depth;
            _isNearer[(old.Line, pixel.Line)] = isNearer;
            _isNearer[(pixel.Line, old.Line)] = !isNearer;
        }

        return isNearer;
    }
}
