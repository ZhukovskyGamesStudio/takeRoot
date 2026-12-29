using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Рисует открытые трубы подвала их настоящей толщиной, в тонах рисунка трубы. Что ближе к зрителю, то закрывает дальнее,
// а трубы одной сети на стыке сливаются
public class BasementPipeLines {
    private const int Size = 32;

    // Кусками такой длины труба появляется вместе с комнатами
    private const int Square = 8;

    // Ближе этого по глубине трубы одной сети соединены, а не проходят одна перед другой
    private const float SameDepth = 0.75f;

    // Доли цвета сети: обводка, блик, середина, тень
    private static readonly Color[] Tones = { new Color32(74, 79, 86, 255), Color.white, new Color32(223, 227, 231, 255), new Color32(169, 175, 182, 255) };

    private struct Pixel {
        public float Depth;
        public int Run, Tone;
        public Vector2Int Cell;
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
    private readonly Dictionary<Vector2Int, Pixel> _pixels = new(), _buried = new();

    public BasementPipeLines(HousePlan plan) {
        _plan = plan;
    }

    // run — номер сети, по нему потом выбирают цвет
    public void Add(BasementPipe pipe, int run) {
        int width = Mathf.RoundToInt(BasementSpace.GetRadius(pipe.Kind, pipe.Thickness) * 2f * Size);
        for (int i = 1; i < pipe.Way.Length; i++) {
            Fill(pipe, run, width, pipe.Way[i - 1], pipe.Way[i], i > 1 || pipe.Start == PipeEnd.Joint, i < pipe.Way.Length - 1 || pipe.End == PipeEnd.Joint);
        }
    }

    // offset — где на карте стоит этаж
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

    private void Fill(BasementPipe pipe, int run, int width, Vector3 from, Vector3 to, bool isStartJoined, bool isEndJoined) {
        bool isUpright = from.x == to.x;
        Vector2Int start = GetPixel(from), end = GetPixel(to), along = isUpright ? Vector2Int.up : Vector2Int.right, across = Vector2Int.one - along;
        bool isForward = isUpright ? start.y <= end.y : start.x <= end.x;
        int before = width / 2, after = width - before;
        // На повороте и стыке труба заходит на всю толщину
        Vector2Int low = Vector2Int.Min(start, end) - across * before - along * ((isForward ? isStartJoined : isEndJoined) ? before : 0);
        Vector2Int high = Vector2Int.Max(start, end) + across * after + along * ((isForward ? isEndJoined : isStartJoined) ? after : 0);
        // Горизонтальная труба, уходящая вглубь: чем выше точка на экране, тем она дальше
        bool isGoingDeep = from.y != to.y;
        Dictionary<Vector2Int, Pixel> pixels = pipe.IsBuried ? _buried : _pixels;
        for (int y = low.y; y < high.y; y++) {
            float screen = (float)y / Size;
            float place = isGoingDeep ? Mathf.Clamp(screen - from.z, Mathf.Min(from.y, to.y), Mathf.Max(from.y, to.y)) : from.y;
            float height = isGoingDeep ? from.z : Mathf.Clamp(screen - from.y, Mathf.Min(from.z, to.z), Mathf.Max(from.z, to.z));
            for (int x = low.x; x < high.x; x++) {
                int side = isUpright ? x - low.x : high.y - 1 - y;
                Pixel pixel = new() { Depth = height - place, Run = run, Tone = side == 0 || side == width - 1 ? 0 : side == 1 ? 1 : side == width - 2 ? 3 : 2 };
                pixel.Cell = new Vector2Int(Mathf.RoundToInt(Mathf.Clamp((float)x / Size, Mathf.Min(from.x, to.x), Mathf.Max(from.x, to.x))), Mathf.RoundToInt(place));
                Put(pixels, new Vector2Int(x, y), pixel);
            }
        }
    }

    private static void Put(Dictionary<Vector2Int, Pixel> pixels, Vector2Int position, Pixel pixel) {
        if (pixels.TryGetValue(position, out Pixel old)) {
            bool isJoined = old.Run == pixel.Run && Mathf.Abs(old.Depth - pixel.Depth) < SameDepth && old.Tone == 0 != (pixel.Tone == 0);
            if (isJoined ? pixel.Tone == 0 : old.Depth > pixel.Depth) {
                return;
            }
        }

        pixels[position] = pixel;
    }

    private static Vector2Int GetPixel(Vector3 point) => Vector2Int.RoundToInt(new Vector2(point.x, point.y + point.z) * Size);
}
