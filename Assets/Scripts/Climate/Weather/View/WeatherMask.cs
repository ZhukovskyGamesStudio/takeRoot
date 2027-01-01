using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    // Где видно небо, где укатано и где лежат листья. Крыша пропала — в комнаты под ней дождь не идёт
    public class WeatherMask {
        private const float FadeTime = 0.35f;

        // Точек на клетку у маски дорог
        private const int PavedDetail = 4;

        private static readonly int Mask = Shader.PropertyToID("_WeatherMask"), Rect = Shader.PropertyToID("_WeatherRect"), LeafPiles = Shader.PropertyToID("_LeafPiles"), PavedMask = Shader.PropertyToID("_PavedMask");

        private readonly RectInt _area;
        private readonly Roof[] _roofs;
        private readonly float[] _open;
        private readonly Color32[] _pixels;
        private readonly Texture2D _texture, _piles, _paved;
        private readonly IFogOfWarService _fog;
        private bool _areWallsOutdated = true;

        public WeatherMask(DistrictPlan plan, Transform root, IFogOfWarService fog) {
            _fog = fog;
            _fog.OnWallsChanged += OnWallsChanged;
            _area = plan.Area;
            _roofs = root.GetComponentsInChildren<Roof>(true).Where(r => Storeys.GetStorey(r.House.yMin) == 0).ToArray();
            _open = Enumerable.Repeat(1f, _roofs.Length).ToArray();
            _pixels = new Color32[_area.width * _area.height];
            _texture = new Texture2D(_area.width, _area.height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            System.Array.Fill(_pixels, new Color32(byte.MaxValue, 0, 0, byte.MaxValue));
            _paved = CreatePaved(plan);
            Shader.SetGlobalTexture(PavedMask, _paved);
            AddObstacles(plan);
            _piles = CreatePiles(plan);
            Shader.SetGlobalTexture(LeafPiles, _piles);
            Upload();
            Vector2 min = _area.min - Vector2.one / 2f;
            Shader.SetGlobalVector(Rect, new Vector4(min.x, min.y, _area.width, _area.height));
        }

        public void Update() {
            bool isChanged = _areWallsOutdated;
            for (int i = 0; i < _roofs.Length; i++) {
                float target = _roofs[i].IsTransparent ? 0f : 1f;
                if (_open[i] != target) {
                    _open[i] = Mathf.MoveTowards(_open[i], target, Time.unscaledDeltaTime / FadeTime);
                    isChanged = true;
                }
            }

            if (isChanged) {
                _areWallsOutdated = false;
                for (int i = 0; i < _roofs.Length; i++) {
                    Fill(_roofs[i].CellsUnderWalls, (byte)(_open[i] * byte.MaxValue));
                    MarkNearCut(_roofs[i].CellsUnderWalls, 0);
                    OpenFacade(_roofs[i]);
                }

                Upload();
            }
        }

        // Целая передняя стена под открытым небом, даже когда за крышу заглянули
        private void OpenFacade(Roof roof) {
            if (!roof.IsTransparent) {
                return;
            }

            for (int x = roof.House.xMin; x < roof.House.xMax; x++) {
                // Над срезанной задней стеной видна не она, а улица за домом
                if (!_fog.IsWallFull(new Vector2Int(x, roof.House.yMax - 1))) {
                    Fill(new RectInt(x, roof.House.yMax, 1, WallsView.FULL_WALL_HEIGHT), byte.MaxValue);
                }

                if (_fog.IsWallFull(new Vector2Int(x, roof.House.yMin))) {
                    RectInt facade = new(x, roof.House.yMin, 1, WallsView.FULL_WALL_HEIGHT);
                    Fill(facade, byte.MaxValue);
                    MarkNearCut(facade, GetNearCut(roof, x));
                }
            }
        }

        // Узкий кусок фасада рядом с открытой комнатой выглядит её частью, и хлопья на нём казались бы снегом в доме.
        // Дальше пелена метели густеет постепенно, иначе на стене был бы виден её прямой край
        private byte GetNearCut(Roof roof, int x) {
            const int reach = 2, fading = 6;
            const byte brightest = 100;
            for (int distance = 1; distance <= reach + fading; distance++) {
                if (IsCutFront(roof, x - distance) || IsCutFront(roof, x + distance)) {
                    return distance <= reach ? byte.MaxValue : (byte)(brightest * (reach + fading + 1 - distance) / fading);
                }
            }

            return 0;
        }

        private bool IsCutFront(Roof roof, int x) => x >= roof.House.xMin && x < roof.House.xMax && !_fog.IsWallFull(new Vector2Int(x, roof.House.yMin));

        private void MarkNearCut(RectInt cells, byte near) {
            foreach (Vector2Int cell in cells.GetCells().Where(_area.Contains)) {
                _pixels[GetIndex(cell)].g = near;
            }
        }

        private void OnWallsChanged() {
            _areWallsOutdated = true;
        }

        public void Dispose() {
            Object.Destroy(_texture);
            Object.Destroy(_piles);
            Object.Destroy(_paved);
            _fog.OnWallsChanged -= OnWallsChanged;
        }

        // Мельче клетки: край косой дороги иначе шёл бы ступенями мимо бордюра
        private Texture2D CreatePaved(DistrictPlan plan) {
            Color32[] pixels = new Color32[_pixels.Length * PavedDetail * PavedDetail];
            foreach (Vector2Int cell in plan.Paths.Concat(plan.ApronCells)) {
                Pave(new RectInt(cell, Vector2Int.one), false);
            }

            foreach (RectInt surface in plan.Surfaces) {
                Pave(surface, false);
            }

            foreach (RectInt lot in plan.Lots) {
                Pave(lot, true);
            }

            foreach (RoadLine road in plan.Roads.Where(r => !r.IsTrack)) {
                for (int i = 1; i < road.Points.Count; i++) {
                    PaveRoad(road.Points[i - 1], road.Points[i], road.Width / 2f);
                }

                if (road.HasSidewalks) {
                    PaveSidewalks(road);
                }
            }

            Texture2D texture = new(_area.width * PavedDetail, _area.height * PavedDetail, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;

            void Pave(RectInt cells, bool isRoad) {
                foreach (Vector2Int cell in cells.GetCells().Where(_area.Contains)) {
                    Vector2Int corner = (cell - _area.position) * PavedDetail;
                    foreach (Vector2Int point in new RectInt(corner, Vector2Int.one * PavedDetail).GetCells()) {
                        Set(point, isRoad ? byte.MaxValue : (byte)0, isRoad ? (byte)0 : byte.MaxValue);
                    }
                }
            }

            void PaveRoad(Vector2 from, Vector2 to, float half) {
                Vector2 along = to - from, corner = _area.position - Vector2.one / 2f;
                Vector2Int min = Vector2Int.FloorToInt((Vector2.Min(from, to) - Vector2.one * (half + 1f) - corner) * PavedDetail), max = Vector2Int.CeilToInt((Vector2.Max(from, to) + Vector2.one * (half + 1f) - corner) * PavedDetail);
                min = Vector2Int.Max(min, Vector2Int.zero);
                max = Vector2Int.Min(max, _area.size * PavedDetail);
                for (int y = min.y; y < max.y; y++) {
                    for (int x = min.x; x < max.x; x++) {
                        Vector2 point = corner + new Vector2(x + 0.5f, y + 0.5f) / PavedDetail;
                        float part = Mathf.Clamp01(Vector2.Dot(point - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
                        // Плавно, чтобы половина приходилась ровно на край
                        float inside = Mathf.Clamp01(0.5f + half - Vector2.Distance(from + along * part, point));
                        Set(new Vector2Int(x, y), (byte)(inside * byte.MaxValue), 0);
                    }
                }
            }

            void PaveSidewalks(RoadLine road) {
                Vector2 corner = _area.position - Vector2.one / 2f, from = road.Points.Aggregate(Vector2.Min), to = road.Points.Aggregate(Vector2.Max);
                float reach = road.Reach + 1f, middle = road.Reach - road.Sidewalk / 2f, length = CityCurve.GetLength(road.Points);
                Vector2Int min = Vector2Int.Max(Vector2Int.FloorToInt((from - Vector2.one * reach - corner) * PavedDetail), Vector2Int.zero);
                Vector2Int max = Vector2Int.Min(Vector2Int.CeilToInt((to + Vector2.one * reach - corner) * PavedDetail), _area.size * PavedDetail);
                RectInt area = new(min, Vector2Int.Max(max - min, Vector2Int.zero));
                bool[] isNear = FindNear(road, area, reach);
                Parallel.For(0, area.height, row => {
                    for (int column = 0; column < area.width; column++) {
                        if (!isNear[row * area.width + column]) {
                            continue;
                        }

                        Vector2Int point = area.position + new Vector2Int(column, row);
                        (float distance, float along) = CityCurve.GetNearest(road.Points, corner + (point + Vector2.one / 2f) / PavedDetail);
                        // За концом улицы тротуар не заворачивает
                        if (along > 0.01f && along < length - 0.01f) {
                            Set(point, 0, (byte)(Mathf.Clamp01(0.5f + road.Sidewalk / 2f - Mathf.Abs(distance - middle)) * byte.MaxValue));
                        }
                    }
                });
            }

            // Косая улица занимает малую часть своего прямоугольника: считать остальное было бы половиной загрузки сцены
            bool[] FindNear(RoadLine road, RectInt area, float reach) {
                bool[] isNear = new bool[area.width * area.height];
                Vector2 corner = _area.position - Vector2.one / 2f;
                for (int i = 1; i < road.Points.Count; i++) {
                    Vector2 from = road.Points[i - 1], along = road.Points[i] - from;
                    int bottom = Mathf.Max(Mathf.FloorToInt((Mathf.Min(from.y, from.y + along.y) - reach - corner.y) * PavedDetail), area.yMin);
                    int top = Mathf.Min(Mathf.CeilToInt((Mathf.Max(from.y, from.y + along.y) + reach - corner.y) * PavedDetail), area.yMax);
                    for (int y = bottom; y < top; y++) {
                        // Кусок улицы, который не дальше reach от этого ряда
                        float up = corner.y + (y + 0.5f) / PavedDetail - from.y;
                        bool isLevel = Mathf.Abs(along.y) < 0.01f;
                        float first = isLevel ? 0f : Mathf.Clamp01((up - reach) / along.y), last = isLevel ? 1f : Mathf.Clamp01((up + reach) / along.y);
                        float left = from.x + Mathf.Min(along.x * first, along.x * last), right = from.x + Mathf.Max(along.x * first, along.x * last);
                        int start = Mathf.Max(Mathf.FloorToInt((left - reach - corner.x) * PavedDetail), area.xMin), end = Mathf.Min(Mathf.CeilToInt((right + reach - corner.x) * PavedDetail), area.xMax);
                        if (start < end) {
                            System.Array.Fill(isNear, true, (y - area.yMin) * area.width + start - area.xMin, end - start);
                        }
                    }
                }

                return isNear;
            }

            void Set(Vector2Int point, byte road, byte path) {
                ref Color32 pixel = ref pixels[point.y * _area.width * PavedDetail + point.x];
                pixel.r = (byte)Mathf.Max(pixel.r, road);
                pixel.g = (byte)Mathf.Max(pixel.g, path);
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
