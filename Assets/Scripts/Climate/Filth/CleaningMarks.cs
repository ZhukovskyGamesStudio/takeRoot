using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Клетки, которые приказано убрать: общая рамка вокруг всех соседних и лёгкая заливка
    public class CleaningMarks {
        // Над предметами, под туманом
        private const int Order = 499;
        private const float Line = 2f / 32f, Fill = 0.16f, Edge = 0.85f;
        private static readonly (Vector2Int side, Rect line)[] Edges = {
            (Vector2Int.up, new Rect(-0.5f, 0.5f - Line, 1f, Line)), (Vector2Int.down, new Rect(-0.5f, -0.5f, 1f, Line)),
            (Vector2Int.left, new Rect(-0.5f, -0.5f, Line, 1f)), (Vector2Int.right, new Rect(0.5f - Line, -0.5f, Line, 1f))
        };

        private readonly Mesh _mesh = new();
        private readonly Color _color;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();

        public CleaningMarks(FilthConfig config, string name, float strength) {
            _color = config.MarkColor;
            _color.a *= strength;
            GameObject view = new(name);
            view.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = config.MarkMaterial;
            renderer.sortingOrder = Order;
        }

        public void Show(IReadOnlyCollection<Vector2Int> cells, Func<Vector2Int, bool> isMarked) {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
            foreach (Vector2Int cell in cells) {
                Add(cell, new Rect(-0.5f, -0.5f, 1f, 1f), Fill);
                foreach ((Vector2Int side, Rect line) in Edges) {
                    if (!isMarked(cell + side)) {
                        Add(cell, line, Edge);
                    }
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void Add(Vector2 cell, Rect area, float alpha) {
            int first = _vertices.Count;
            _vertices.Add(cell + area.min);
            _vertices.Add(cell + new Vector2(area.xMin, area.yMax));
            _vertices.Add(cell + area.max);
            _vertices.Add(cell + new Vector2(area.xMax, area.yMin));
            Color color = _color;
            color.a *= alpha;
            for (int i = 0; i < 4; i++) {
                _colors.Add(color);
            }

            _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }
}
