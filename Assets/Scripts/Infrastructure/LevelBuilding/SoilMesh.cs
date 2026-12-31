using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevelGeneration {
    // Грунт вокруг подвалов: один рисунок мозаикой. Она считается от начала карты, поэтому куски, положенные друг на друга, не отличить
    public static class SoilMesh {
        // Земля не освещена ничем: чуть светлее рисунка, чтобы не была чёрной, но темнее пола
        private static readonly Vector4 Tint = new(1.45f, 1.45f, 1.45f, 1f);

        // Пока рисунка нет
        private static readonly Color PlainSoil = new(0.27f, 0.21f, 0.16f);

        public static MeshRenderer Create(string name, RectInt cells, LevelGenerationConfig config, int order, Transform parent) {
            Sprite soil = config.Soil;
            bool isPlain = soil == null;
            // Клетка с целыми координатами занимает по полклетки в каждую сторону от них
            Rect area = new(cells.position - Vector2.one / 2f, cells.size);
            Texture2D texture = isPlain ? Texture2D.whiteTexture : soil.texture;
            Vector2 tile = isPlain ? area.size : soil.rect.size / soil.pixelsPerUnit;
            Rect uv = isPlain ? new Rect(0f, 0f, 1f, 1f) : new Rect(soil.textureRect.position / new Vector2(texture.width, texture.height), soil.textureRect.size / new Vector2(texture.width, texture.height));
            Mesh mesh = CreateMesh(area, isPlain ? area.min : -Vector2.one / 2f, tile, uv, isPlain ? PlainSoil : Color.white);
            GameObject view = new(name);
            view.transform.SetParent(parent, false);
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = config.TileMaterial;
            MaterialPropertyBlock block = new();
            block.SetTexture("_MainTex", texture);
            if (!isPlain) {
                // Не цветом вершин: ярче единицы они могут не сохраниться
                block.SetVector("_Color", Tint);
            }

            renderer.SetPropertyBlock(block);
            renderer.sortingOrder = order;
            return renderer;
        }

        // origin — от какой точки карты отсчитывается мозаика. Крайние куски обрезаны по area
        private static Mesh CreateMesh(Rect area, Vector2 origin, Vector2 tile, Rect uv, Color color) {
            List<Vector3> vertices = new();
            List<Vector2> uvs = new();
            List<int> triangles = new();
            Vector2Int first = Vector2Int.FloorToInt((area.min - origin) / tile), last = Vector2Int.CeilToInt((area.max - origin) / tile);
            for (int y = first.y; y < last.y; y++) {
                for (int x = first.x; x < last.x; x++) {
                    Vector2 corner = origin + new Vector2(x, y) * tile;
                    Vector2 min = Vector2.Max(corner, area.min), max = Vector2.Min(corner + tile, area.max);
                    if (min.x < max.x && min.y < max.y) {
                        AddQuad(min, max, uv.position + (min - corner) / tile * uv.size, uv.position + (max - corner) / tile * uv.size);
                    }
                }
            }

            Color[] colors = new Color[vertices.Count];
            System.Array.Fill(colors, color);
            Mesh mesh = new() { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            return mesh;

            void AddQuad(Vector2 min, Vector2 max, Vector2 uvMin, Vector2 uvMax) {
                int start = vertices.Count;
                vertices.AddRange(new Vector3[] { min, new(min.x, max.y), max, new(max.x, min.y) });
                uvs.AddRange(new[] { uvMin, new Vector2(uvMin.x, uvMax.y), uvMax, new Vector2(uvMax.x, uvMin.y) });
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
        }
    }
}
