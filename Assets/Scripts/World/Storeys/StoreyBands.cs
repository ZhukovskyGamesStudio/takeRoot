using System.Collections.Generic;
using UnityEngine;

// Карта поделена на полосы этажей. Рисовать свет сразу на всех дорого, а видно от силы два
public class StoreyBands {
    private readonly List<RectInt> _areas = new();
    private readonly List<int> _storeys = new();

    public int Count => _areas.Count;
    public int MaxHeight { get; }

    public StoreyBands(RectInt cells) {
        int start = cells.yMin;
        for (int y = cells.yMin + 1; y <= cells.yMax; y++) {
            if (y < cells.yMax && Storeys.GetStorey(y) == Storeys.GetStorey(start)) {
                continue;
            }

            _areas.Add(new RectInt(cells.xMin, start, cells.width, y - start));
            _storeys.Add(Storeys.GetStorey(start));
            MaxHeight = Mathf.Max(MaxHeight, y - start);
            start = y;
        }
    }

    public RectInt GetArea(int band) => _areas[band];

    public int GetBand(int storey) => Mathf.Max(0, _storeys.IndexOf(storey));

    public int GetBand(float y) => GetBand(Storeys.GetStorey(y));
}
