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
            List<PipePiece> pieces = PipeTiler.Lay(plan, pipes, isCutWithWall);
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

            if (group.Wall is { } wall) {
                // Стену срезало: труба подвала просвечивает, как окно, а стояк в квартире срезан вместе со стеной
                Vector2Int left = new(Mathf.FloorToInt(low.x * Pixel + HalfCell), wall);
                WallDecor decor = new GameObject("PipesOnWall").AddComponent<WallDecor>();
                decor.transform.SetParent(parent, false);
                decor.transform.position = (Vector2)(left + position);
                decor.Init(Mathf.Max(1, Mathf.CeilToInt(high.x * Pixel - HalfCell) - left.x + 1), mesh, isCutWithWall);
                parent = decor.transform;
            }

            view.transform.SetParent(parent, false);
            view.transform.position = place + position;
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
