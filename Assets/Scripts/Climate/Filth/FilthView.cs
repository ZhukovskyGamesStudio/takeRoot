using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Грязь на полу под предметами. У квадрата карты по сетке на каждый вид, и собираются они, только когда попадают в кадр
    public class FilthView {
        // Над коврами (у них −50) и лужами, под мебелью. Каждый вид целиком поверх прошлого: пыль не ложится на землю, а следы видны всегда
        private static readonly (FilthKind kind, int order)[] Layers = { (FilthKind.Litter, -48), (FilthKind.Dirt, -47), (FilthKind.Prints, -46) };
        private const int PictureSize = 64, CellSize = 32, MaxShift = 5, MaxLightShift = 11, VariantStepX = 2, VariantStepY = 3, MaxCameras = 8, ShiftSalt = 21, WaySalt = 22, WaySize = 4;
        private static readonly int MainTexture = Shader.PropertyToID("_MainTex");

        private readonly Dictionary<Vector2Int, FilthChunk> _chunks;
        private readonly Dictionary<FilthChunk, (Mesh[] layers, int version)> _shown = new();
        private readonly Camera[] _cameras = new Camera[MaxCameras];
        private readonly Material _material;
        private readonly MaterialPropertyBlock _look = new();
        private readonly Transform _root = new GameObject("Filth").transform;
        private readonly Vector2 _picture;
        private readonly int _variants;

        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector2> _uvs = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();

        public FilthView(FilthConfig config, Dictionary<Vector2Int, FilthChunk> chunks) {
            _chunks = chunks;
            _material = config.Material;
            _look.SetTexture(MainTexture, config.Sheet);
            _picture = new Vector2((float)PictureSize / config.Sheet.width, (float)PictureSize / config.Sheet.height);
            _variants = config.Sheet.width / PictureSize;
        }

        public void Update() {
            int count = Camera.GetAllCameras(_cameras);
            for (int i = 0; i < count; i++) {
                if (_cameras[i].orthographic) {
                    ShowIn(_cameras[i]);
                }
            }
        }

        private void ShowIn(Camera camera) {
            Vector2 half = new(camera.orthographicSize * camera.aspect + 1f, camera.orthographicSize + 1f), center = camera.transform.position;
            Vector2Int min = FilthChunk.GetNumber(Vector2Int.FloorToInt(center - half)), max = FilthChunk.GetNumber(Vector2Int.CeilToInt(center + half));
            for (int x = min.x; x <= max.x; x++) {
                for (int y = min.y; y <= max.y; y++) {
                    if (_chunks.TryGetValue(new Vector2Int(x, y), out FilthChunk chunk)) {
                        Show(chunk);
                    }
                }
            }
        }

        private void Show(FilthChunk chunk) {
            if (!_shown.TryGetValue(chunk, out (Mesh[] layers, int version) shown)) {
                shown.layers = Layers.Select(l => Create(chunk, l.kind, l.order)).ToArray();
            }

            if (shown.version != chunk.Version) {
                for (int i = 0; i < Layers.Length; i++) {
                    Draw(chunk, Layers[i].kind, shown.layers[i]);
                }

                _shown[chunk] = (shown.layers, chunk.Version);
            }
        }

        private Mesh Create(FilthChunk chunk, FilthKind kind, int order) {
            GameObject view = new($"Filth {chunk.Number} {kind}");
            view.transform.SetParent(_root, false);
            Mesh mesh = new();
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.SetPropertyBlock(_look);
            renderer.sortingOrder = order;
            return mesh;
        }

        private void Draw(FilthChunk chunk, FilthKind kind, Mesh mesh) {
            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();
            for (int i = 0; i < FilthChunk.Size * FilthChunk.Size; i++) {
                Vector2Int cell = chunk.GetCell(i);
                int level = chunk.GetLevel(cell);
                if (level > 0 && chunk.GetKind(cell) == kind) {
                    AddPicture(cell, (int)kind * FilthChunk.MaxLevel + level - 1, kind == FilthKind.Prints);
                }
            }

            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
        }

        // Сдвиг на целые пиксели и отражения, чтобы сетка клеток не читалась
        private void AddPicture(Vector2Int cell, int row, bool isTrail) {
            uint shift = CellHash.Get(cell, ShiftSalt);
            // Тот же рисунок повторяется не ближе чем через три с половиной клетки
            int variant = (int)Mathf.Repeat(cell.x * VariantStepX + cell.y * VariantStepY, _variants);
            // Следы рядом ведут в одну сторону, поэтому отражаются вместе
            uint flip = isTrail ? CellHash.Get(new Vector2Int(cell.x / WaySize, cell.y / WaySize), WaySalt) : shift >> 16;
            // Одинокое пятнышко первой ступени уходит с середины плитки дальше
            int reach = row % FilthChunk.MaxLevel == 0 ? MaxLightShift : MaxShift, range = reach * 2 + 1;
            Vector2 center = cell + new Vector2((int)(shift % (uint)range) - reach, (int)(shift / (uint)range % (uint)range) - reach) / CellSize;
            Vector2 half = Vector2.one * ((float)PictureSize / CellSize / 2f);
            // Строки на листе идут сверху вниз
            Vector2 min = new(variant * _picture.x, 1f - (row + 1) * _picture.y), max = min + _picture;
            if ((flip & 1) == 1) {
                (min.x, max.x) = (max.x, min.x);
            }

            if ((flip >> 1 & 1) == 1) {
                (min.y, max.y) = (max.y, min.y);
            }

            int first = _vertices.Count;
            _vertices.Add(center - half);
            _vertices.Add(center + new Vector2(-half.x, half.y));
            _vertices.Add(center + half);
            _vertices.Add(center + new Vector2(half.x, -half.y));
            _uvs.Add(min);
            _uvs.Add(new Vector2(min.x, max.y));
            _uvs.Add(max);
            _uvs.Add(new Vector2(max.x, min.y));
            for (int i = 0; i < 4; i++) {
                _colors.Add(Color.white);
            }

            _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }
}
