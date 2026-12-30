using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Сшивает куски труб в сетки: по одной на каждую глубину и участок стены, а не по объекту на кусок
    public static class PipesView {
        private const float Pixel = 1f / 32f, HalfCell = 0.5f;

        // Тени лежат на полу под мебелью и поселенцами
        private const int FloorShadowOrder = -94;

        private static Material _material;

        public static void Create(string name, HousePlan plan, IEnumerable<(BasementPipe, PipeLook)> pipes, Vector2Int position, Transform root, LevelGenerationConfig config, bool isCutWithWall = false) {
            List<PipePiece> pieces = PipeTiler.Lay(plan, pipes, isCutWithWall).SelectMany(Split).ToList();
            if (pieces.Count == 0) {
                return;
            }

            // Рисунок у всех труб один, поэтому и материал один на всю карту
            if (_material == null || _material.mainTexture != config.Pipes) {
                _material = new Material(config.TileMaterial) { mainTexture = config.Pipes };
            }

            Transform parent = new GameObject(name).transform;
            parent.SetParent(root, false);
            foreach (IGrouping<PipeGroup, PipePiece> group in pieces.GroupBy(p => p.Group)) {
                CreateGroup(group.Key, group.ToList(), position, parent, config.Pipes, isCutWithWall);
            }
        }

        // Прозрачность записана в углах кусков, поэтому они не больше клетки: иначе труба погасла бы далеко от поселенца
        private static IEnumerable<PipePiece> Split(PipePiece piece) {
            const int cell = 32;
            if (piece.Group.IsOnFloor || piece.Source.width <= cell && piece.Source.height <= cell) {
                yield return piece;
                yield break;
            }

            for (int x = 0; x < piece.Source.width; x += cell) {
                for (int y = 0; y < piece.Source.height; y += cell) {
                    Vector2Int size = new(Mathf.Min(cell, piece.Source.width - x), Mathf.Min(cell, piece.Source.height - y));
                    // У листа y сверху вниз, у карты снизу вверх
                    yield return new PipePiece {
                        Source = new RectInt(piece.Source.x + x, piece.Source.yMax - y - size.y, size.x, size.y), Target = piece.Target + new Vector2Int(x, y), Depth = piece.Depth, Rank = piece.Rank, Group = piece.Group
                    };
                }
            }
        }

        private static void CreateGroup(PipeGroup group, List<PipePiece> pieces, Vector2Int position, Transform parent, Texture sheet, bool isCutWithWall) {
            // Верх стояка закрывает срез на его нижней части
            const float aboveCut = 0.01f;
            Vector2Int low = pieces.Select(p => p.Target).Aggregate(Vector2Int.Min), high = pieces.Select(p => p.Target + p.Source.size).Aggregate(Vector2Int.Max);
            GameObject view = new("Pipes");
            // По этой точке решается, что ближе: труба, поселенец или мебель
            Vector2 place = new((low.x + high.x) / 2 * Pixel, pieces.Max(p => p.Depth) * Pixel - (group.Wall == null ? 0f : aboveCut));
            Mesh mesh = CreateMesh(pieces, place, sheet);
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            if (group.IsOnFloor) {
                renderer.sortingOrder = FloorShadowOrder;
            } else {
                // Сетки сортируются по середине своих границ, а нужна глубина трубы
                Vector2 size = new((high.x - low.x) * Pixel, 2f * Mathf.Max(high.y * Pixel - place.y, place.y - low.y * Pixel));
                renderer.localBounds = new Bounds(Vector3.zero, size);
            }

            view.transform.SetParent(parent, false);
            view.transform.position = place + position;
            if (group.IsOnFloor) {
                return;
            }

            // Стену срезало: труба подвала просвечивает, как окно, а стояк в квартире срезан вместе со стеной
            int left = Mathf.FloorToInt(low.x * Pixel + HalfCell), right = Mathf.CeilToInt(high.x * Pixel - HalfCell);
            int width = Mathf.Max(1, right - left + 1);
            if (group.Span is { } span) {
                (left, width) = span;
            }

            Vector2Int wall = new Vector2Int(left, group.Wall ?? 0) + position;
            view.AddComponent<FadingPipes>().Init(mesh, place + position, place.y + position.y, wall, group.Wall == null ? 0 : width, isCutWithWall);
        }

        private static Mesh CreateMesh(List<PipePiece> pieces, Vector2 origin, Texture sheet) {
            int count = pieces.Count * 4;
            Vector3[] vertices = new Vector3[count];
            Vector2[] uv = new Vector2[count];
            Color[] colors = new Color[count];
            int[] triangles = new int[pieces.Count * 6];
            for (int i = 0; i < pieces.Count; i++) {
                PipePiece piece = pieces[i];
                Rect place = new((Vector2)piece.Target * Pixel - origin, (Vector2)piece.Source.size * Pixel);
                // У листа строки сверху вниз, у текстуры снизу вверх
                Rect source = new(piece.Source.x / (float)sheet.width, 1f - piece.Source.yMax / (float)sheet.height, piece.Source.width / (float)sheet.width, piece.Source.height / (float)sheet.height);
                int first = i * 4;
                for (int corner = 0; corner < 4; corner++) {
                    // По кругу: снизу слева, сверху слева, сверху справа, снизу справа
                    Vector2 side = new(corner / 2, corner is 1 or 2 ? 1f : 0f);
                    vertices[first + corner] = Rect.NormalizedToPoint(place, side);
                    uv[first + corner] = Rect.NormalizedToPoint(source, side);
                    colors[first + corner] = Color.white;
                }

                (triangles[i * 6], triangles[i * 6 + 1], triangles[i * 6 + 2]) = (first, first + 1, first + 2);
                (triangles[i * 6 + 3], triangles[i * 6 + 4], triangles[i * 6 + 5]) = (first, first + 2, first + 3);
            }

            Mesh mesh = new() { indexFormat = count > ushort.MaxValue ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
