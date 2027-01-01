using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Заливка комнаты одним цветом, только по разведанным клеткам
    public class RoomMesh {
        private readonly Mesh _mesh = new();
        private readonly GameObject _object;
        private readonly List<Vector3> _vertices = new();
        private readonly List<int> _triangles = new();
        private readonly List<Color> _colors = new();
        private Color _color;

        public Vector2 Center { get; private set; }
        public int Count { get; private set; }

        public RoomMesh(Transform parent, Material material, int order) {
            _object = new GameObject("Room", typeof(MeshFilter), typeof(MeshRenderer));
            _object.transform.SetParent(parent, false);
            _object.GetComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = _object.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
        }

        public void SetActive(bool isActive) => _object.SetActive(isActive);

        // Клетки только добавляются: разведанное туманом обратно не закрывается
        public bool SetCells(IEnumerable<Vector2Int> cells, Func<Vector2Int, bool> isOpened) {
            List<Vector2Int> opened = cells.Where(isOpened).ToList();
            if (opened.Count == Count) {
                return false;
            }

            Count = opened.Count;
            _vertices.Clear();
            _triangles.Clear();
            foreach (Vector2Int cell in opened) {
                AddCell(cell);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetTriangles(_triangles, 0);
            Paint(_color);
            Center = GetCenter(opened);
            return true;
        }

        public void Paint(Color color) {
            _color = color;
            _colors.Clear();
            _colors.AddRange(Enumerable.Repeat(color, _vertices.Count));
            _mesh.SetColors(_colors);
        }

        private void AddCell(Vector2Int cell) {
            const float half = 0.5f;
            int first = _vertices.Count;
            _vertices.Add(new Vector3(cell.x - half, cell.y - half));
            _vertices.Add(new Vector3(cell.x - half, cell.y + half));
            _vertices.Add(new Vector3(cell.x + half, cell.y + half));
            _vertices.Add(new Vector3(cell.x + half, cell.y - half));
            _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        // Ближайшая к середине клетка самой комнаты: у изогнутого коридора середина в стене
        private static Vector2 GetCenter(List<Vector2Int> cells) {
            if (cells.Count == 0) {
                return default;
            }

            Vector2 middle = new((float)cells.Average(c => c.x), (float)cells.Average(c => c.y));
            Vector2Int nearest = cells.OrderBy(c => (c - middle).sqrMagnitude).First();
            return (nearest - middle).sqrMagnitude < 1f ? middle : nearest;
        }
    }
}
