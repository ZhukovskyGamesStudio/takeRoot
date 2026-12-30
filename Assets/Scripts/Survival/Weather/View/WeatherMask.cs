using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    // Где видно небо и где укатано. Крыша пропала — в комнаты под ней дождь не идёт
    public class WeatherMask {
        private const float FadeTime = 0.35f;

        private static readonly int Mask = Shader.PropertyToID("_WeatherMask"), Rect = Shader.PropertyToID("_WeatherRect"), LeafPiles = Shader.PropertyToID("_LeafPiles");

        private readonly RectInt _area;
        private readonly Roof[] _roofs;
        private readonly float[] _open;
        private readonly Color32[] _pixels;
        private readonly Texture2D _texture, _piles;

        public WeatherMask(DistrictPlan plan, Transform root) {
            _area = plan.Area;
            _roofs = root.GetComponentsInChildren<Roof>(true).Where(r => Storeys.GetStorey(r.House.yMin) == 0).ToArray();
            _open = Enumerable.Repeat(1f, _roofs.Length).ToArray();
            _pixels = new Color32[_area.width * _area.height];
            _texture = new Texture2D(_area.width, _area.height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            System.Array.Fill(_pixels, new Color32(byte.MaxValue, 0, 0, byte.MaxValue));
            AddPaved(plan);
            AddObstacles(plan);
            _piles = CreatePiles(plan);
            Shader.SetGlobalTexture(LeafPiles, _piles);
            Upload();
            Vector2 min = _area.min - Vector2.one / 2f;
            Shader.SetGlobalVector(Rect, new Vector4(min.x, min.y, _area.width, _area.height));
        }

        public void Update() {
            bool isChanged = false;
            for (int i = 0; i < _roofs.Length; i++) {
                float target = _roofs[i].IsTransparent ? 0f : 1f;
                if (_open[i] != target) {
                    _open[i] = Mathf.MoveTowards(_open[i], target, Time.unscaledDeltaTime / FadeTime);
                    Fill(_roofs[i].CellsUnderWalls, (byte)(_open[i] * byte.MaxValue));
                    isChanged = true;
                }
            }

            if (isChanged) {
                Upload();
            }
        }

        public void Dispose() {
            Object.Destroy(_texture);
            Object.Destroy(_piles);
        }

        private void AddPaved(DistrictPlan plan) {
            const byte trampled = 130;
            foreach (Vector2Int cell in plan.Paths.Concat(plan.Surfaces.SelectMany(s => s.GetCells()))) {
                SetPaved(cell, trampled);
            }

            foreach (RoadLine road in plan.Roads.Where(r => !r.IsTrack)) {
                foreach (Vector2Int cell in GetCells(road)) {
                    SetPaved(cell, byte.MaxValue);
                }
            }

            foreach (RectInt lot in plan.Lots) {
                foreach (Vector2Int cell in lot.GetCells()) {
                    SetPaved(cell, byte.MaxValue);
                }
            }
        }

        // Лужа не лежит под стеной, кустом и на люке, а капля не разбивается об отвесные доски
        private void AddObstacles(DistrictPlan plan) {
            const int fenceHeight = 2;
            foreach (PlacedHouse house in plan.Houses) {
                foreach (RectInt block in house.Plan.GetBlocks()) {
                    RectInt area = new(block.position + house.Position, block.size);
                    MarkDry(area, 1);
                    MarkUpright(new RectInt(area.xMin, area.yMin, area.width, WallsView.FULL_WALL_HEIGHT + house.Lift));
                }
            }

            foreach (FencePlan fence in plan.Fences) {
                MarkDry(fence.Area, 0);
                MarkUpright(new RectInt(fence.Area.position, fence.Area.size + Vector2Int.up * fenceHeight));
            }

            foreach (FurniturePlan item in plan.Objects) {
                MarkDry(item.Footprint, 0);
            }

            foreach (NetworkNode node in plan.Networks.Nodes) {
                MarkDry(new RectInt(Vector2Int.RoundToInt(node.Position), Vector2Int.one), 1);
            }
        }

        private void MarkDry(RectInt cells, int gap) {
            foreach (Vector2Int cell in new RectInt(cells.position - Vector2Int.one * gap, cells.size + Vector2Int.one * (2 * gap)).GetCells().Where(_area.Contains)) {
                _pixels[GetIndex(cell)].a = 0;
            }
        }

        private void MarkUpright(RectInt cells) {
            foreach (Vector2Int cell in cells.GetCells().Where(_area.Contains)) {
                _pixels[GetIndex(cell)].b = byte.MaxValue;
            }
        }

        // Листья падают вокруг ствола, гуще всего у него самого
        private Texture2D CreatePiles(DistrictPlan plan) {
            const float radius = 4.5f;
            byte[] piles = new byte[_pixels.Length];
            foreach (FurniturePlan tree in plan.Objects.Where(o => o.Type is FurnitureType.Birch or FurnitureType.RegularTree or FurnitureType.YoungTree)) {
                Vector2 trunk = tree.Footprint.center - Vector2.one / 2f;
                Vector2Int min = Vector2Int.FloorToInt(trunk - Vector2.one * radius);
                foreach (Vector2Int cell in new RectInt(min, Vector2Int.one * Mathf.CeilToInt(2f * radius + 1f)).GetCells().Where(_area.Contains)) {
                    // Круг на земле мы видим сплюснутым
                    float distance = ((cell - trunk) * new Vector2(1f, 1.6f)).magnitude / radius;
                    int index = GetIndex(cell);
                    piles[index] = (byte)Mathf.Max(piles[index], Mathf.Clamp01(1.15f - distance) * byte.MaxValue);
                }
            }

            Texture2D texture = new(_area.width, _area.height, TextureFormat.R8, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixelData(piles, 0);
            texture.Apply(false);
            return texture;
        }

        private static IEnumerable<Vector2Int> GetCells(RoadLine road) {
            float half = road.Width / 2f;
            for (int i = 1; i < road.Points.Count; i++) {
                Vector2 from = road.Points[i - 1], to = road.Points[i], along = to - from;
                Vector2Int min = Vector2Int.FloorToInt(Vector2.Min(from, to) - Vector2.one * half), max = Vector2Int.CeilToInt(Vector2.Max(from, to) + Vector2.one * half);
                foreach (Vector2Int cell in new RectInt(min, max - min + Vector2Int.one).GetCells()) {
                    float part = Mathf.Clamp01(Vector2.Dot(cell - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
                    if ((from + along * part - cell).sqrMagnitude <= half * half) {
                        yield return cell;
                    }
                }
            }
        }

        private void SetPaved(Vector2Int cell, byte value) {
            if (_area.Contains(cell)) {
                int index = GetIndex(cell);
                _pixels[index].g = (byte)Mathf.Max(_pixels[index].g, value);
            }
        }

        private void Fill(RectInt cells, byte open) {
            foreach (Vector2Int cell in cells.GetCells()) {
                if (_area.Contains(cell)) {
                    _pixels[GetIndex(cell)].r = open;
                }
            }
        }

        private int GetIndex(Vector2Int cell) => (cell.y - _area.y) * _area.width + cell.x - _area.x;

        private void Upload() {
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            Shader.SetGlobalTexture(Mask, _texture);
        }
    }
}
