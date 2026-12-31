using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Рисует трубы, которым не подходит сетка клеток: те же шесть точек поперёк и те же тона, что у рисунка трубы.
// Сначала собираются все точки, поэтому стыки гладкие, а на пересечении верхняя труба прерывает нижнюю
public class FloorPipeLines {
    private const int Size = 32;

    // Труба от середины: столько точек влево и вниз, столько вправо и вверх
    private const int Before = 3, After = 2;

    // Фланец поперёк трубы
    private const int CollarLength = 2, CollarOut = 2;

    // Доли цвета сети: обводка, блик, середина, тень
    private static readonly Color[] Tones = { new Color32(74, 79, 86, 255), Color.white, new Color32(223, 227, 231, 255), new Color32(169, 175, 182, 255) };

    private readonly Dictionary<Vector2Int, int> _pixels = new();

    // offset — где на карте стоит дом
    public FloorPipeLines(IEnumerable<FloorPipe> pipes, Vector2Int offset) {
        List<(RectInt Area, bool IsUpright)> parts = new(), collars = new();
        foreach (FloorPipe pipe in pipes) {
            Vector2Int[] way = pipe.Way.Select(p => Vector2Int.RoundToInt((p + offset) * Size)).ToArray();
            for (int i = 1; i < way.Length; i++) {
                bool isUpright = way[i].x == way[i - 1].x;
                Vector2Int low = Vector2Int.Min(way[i - 1], way[i]), high = Vector2Int.Max(way[i - 1], way[i]), along = isUpright ? Vector2Int.up : Vector2Int.right, across = Vector2Int.one - along;
                bool isStartOpen = i == 1 && pipe.Start != FloorPipeEnd.Joint, isEndOpen = i == way.Length - 1 && pipe.End != FloorPipeEnd.Joint, isForward = way[i - 1] == low;
                // На стыке труба заходит на всю толщину соседней
                low -= across * Before + along * ((isForward ? isStartOpen : isEndOpen) ? 0 : Before);
                high += across * (After + 1) + along * ((isForward ? isEndOpen : isStartOpen) ? 0 : After + 1);
                parts.Add((new RectInt(low, high - low), isUpright));
            }

            if (pipe.Start == FloorPipeEnd.Flange) {
                collars.Add((GetCollar(way[0], way[1]), way[0].x == way[1].x));
            }

            if (pipe.End == FloorPipeEnd.Flange) {
                collars.Add((GetCollar(way[^1], way[^2]), way[^1].x == way[^2].x));
            }
        }

        parts.ForEach(p => Fill(p.Area));
        // Лежащие поверх отвесных
        foreach ((RectInt area, bool isUpright) in parts.OrderByDescending(p => p.IsUpright)) {
            foreach (Vector2Int pixel in area.allPositionsWithin) {
                int depth = isUpright ? pixel.x - area.xMin : area.yMax - 1 - pixel.y, last = Before + After;
                if (depth > 0 && depth < last) {
                    _pixels[pixel] = depth == 1 ? 1 : depth == last - 1 ? 3 : 2;
                }
            }
        }

        collars.ForEach(c => Fill(c.Area));
        foreach ((RectInt area, bool _) in collars) {
            foreach (Vector2Int pixel in area.allPositionsWithin) {
                bool isEdge = pixel.x == area.xMin || pixel.y == area.yMin || pixel.x == area.xMax - 1 || pixel.y == area.yMax - 1;
                if (!isEdge) {
                    _pixels[pixel] = pixel.y == area.yMax - 2 ? 1 : pixel.y == area.yMin + 1 ? 3 : 2;
                }
            }
        }
    }

    // Другая труба проходит сверху
    public void CutUnder(FloorPipeLines above) {
        foreach (Vector2Int pixel in above._pixels.Keys) {
            _pixels.Remove(pixel);
        }
    }

    // По линии на каждый тон: красится линия целиком
    public IEnumerable<(PixelLine Line, Color Tone)> Create() {
        foreach (IGrouping<int, Vector2Int> tone in _pixels.GroupBy(p => p.Value, p => p.Key)) {
            PixelLine line = new();
            line.AddPixels(tone);
            yield return (line, Tones[tone.Key]);
        }
    }

    // Стоит на самом конце, толщиной наружу и внутрь
    private static RectInt GetCollar(Vector2Int end, Vector2Int next) {
        Vector2Int along = end.x == next.x ? Vector2Int.up : Vector2Int.right, across = Vector2Int.one - along;
        Vector2Int low = end - along * CollarLength - across * (Before + CollarOut), high = end + along * (CollarLength + 1) + across * (After + CollarOut + 1);
        return new RectInt(low, high - low);
    }

    private void Fill(RectInt area) {
        foreach (Vector2Int pixel in area.allPositionsWithin) {
            _pixels[pixel] = 0;
        }
    }
}
