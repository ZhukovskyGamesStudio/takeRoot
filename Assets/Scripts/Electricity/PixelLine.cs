using System.Collections.Generic;
using UnityEngine;

// Провода из целых пикселей, как всё остальное в игре: обычная линия получилась бы гладкой
public class PixelLine {
    private const float Pixel = 1f / 32f;

    private readonly List<Vector3> _vertices = new();
    private readonly List<Vector2> _uv = new();
    private readonly List<Color> _colors = new();
    private readonly List<int> _triangles = new();

    // Провисает на sag посередине. start и end — какую часть длины рисовать, dash — штрих и пропуск такой длины в пикселях
    public void Add(Vector2 from, Vector2 to, float sag, Color color, int thickness = 1, float start = 0f, float end = 1f, int dash = 0) {
        AddBent(from, to, Vector2.down * sag, color, thickness, start, end, dash);
    }

    // То же, но середина отклоняется в любую сторону
    public void AddBent(Vector2 from, Vector2 to, Vector2 bend, Color color, int thickness = 1, float start = 0f, float end = 1f, int dash = 0) {
        int count = Mathf.Max(1, Mathf.CeilToInt(((to - from).magnitude + bend.magnitude * 4f) / Pixel));
        Vector2Int? corner = null;
        Vector2Int last = default;
        for (int i = Mathf.FloorToInt(count * start); i <= count * end; i++) {
            // Штрихи отсчитываются от начала всей линии, поэтому на стыке кусков не сбиваются
            if (dash > 0 && i / dash % 2 == 1) {
                Finish();
                continue;
            }

            Vector2Int next = GetPixel(i / (float)count);
            // Пока линия идёт ровно, это один прямоугольник
            if (corner is { } begin && next.x != begin.x && next.y != begin.y) {
                Finish();
            }

            corner ??= next;
            last = next;
        }

        Finish();

        void Finish() {
            if (corner is { } first) {
                AddRect(first, last, thickness, color);
            }

            corner = null;
        }

        Vector2Int GetPixel(float t) => Vector2Int.FloorToInt((Vector2.Lerp(from, to, t) + bend * (4f * t * (1f - t))) / Pixel);
    }

    private void AddRect(Vector2Int from, Vector2Int to, int thickness, Color color) {
        Vector2 min = (Vector2)Vector2Int.Min(from, to) * Pixel, max = (Vector2)(Vector2Int.Max(from, to) + Vector2Int.one * thickness) * Pixel;
        int first = _vertices.Count;
        _vertices.Add(min);
        _vertices.Add(new Vector3(min.x, max.y));
        _vertices.Add(max);
        _vertices.Add(new Vector3(max.x, min.y));
        for (int i = 0; i < 4; i++) {
            _uv.Add(Vector2.one / 2f);
            _colors.Add(color);
        }

        _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
    }

    public MeshRenderer Create(string name, Transform parent, Material material, int order) {
        Mesh mesh = new() { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(_vertices);
        mesh.SetUVs(0, _uv);
        mesh.SetColors(_colors);
        mesh.SetTriangles(_triangles, 0);
        GameObject lines = new(name);
        lines.transform.SetParent(parent, false);
        lines.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = lines.AddComponent<MeshRenderer>();
        // Материал спрайтов ждёт рисунок, а у линии его нет
        renderer.sharedMaterial = material;
        MaterialPropertyBlock block = new();
        block.SetTexture("_MainTex", Texture2D.whiteTexture);
        renderer.SetPropertyBlock(block);
        renderer.sortingOrder = order;
        return renderer;
    }
}
