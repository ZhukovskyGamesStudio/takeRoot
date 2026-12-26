using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace LevelGeneration {
    // Заменяет нарисованный город сгенерированной улицей. Работает до построения карты проходимости,
    // поэтому остальная игра не отличает такой уровень от обычного
    public class StreetBuilder {
        private const string RoadTilemap = "CarRoad", PondTilemap = "Pond";
        private const int HouseFloorOrder = -95;
        private const float WallpaperShift = 0.1f;
        private const int ZombieDistance = 45;

        // Готовая россыпь травы и камней: лужи и валуны на участках лишние, высокой травы посреди газона мало
        private static readonly string[] UnwantedDecor = { "puddle", "stone_big" };
        private const string TallGrass = "grass_big";
        private const float TallGrassChance = 0.35f;
        private const int DecorShift = 12;

        private readonly LevelGenerationConfig _config;
        private readonly StreetPlan _plan;
        private readonly Dictionary<TilemapType, Tilemap> _tilemaps;
        private readonly Transform _grid;
        private readonly Transform _root;
        private readonly Tilemap _houseFloors, _wallpapers;
        private readonly YardBuilder _yards;

        public StreetBuilder(LevelGenerationConfig config, StreetPlan plan) {
            _config = config;
            _plan = plan;
            _tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.IsMain)
                .ToDictionary(t => t.Type, t => t.Tilemap != null ? t.Tilemap : t.GetComponent<Tilemap>());
            _grid = _tilemaps[TilemapType.Grass].transform.parent;
            _root = new GameObject("Street").transform;
            _houseFloors = CreateTilemap("HouseFloors", TilemapType.Floor);
            _houseFloors.GetComponent<TilemapRenderer>().sortingOrder = HouseFloorOrder;
            _wallpapers = CreateWallpapers();
            _yards = new YardBuilder(config, _root);
        }

        public void Build() {
            ClearCity();
            DrawStreet();
            foreach (PlacedHouse house in _plan.Houses) {
                DrawHouse(house);
            }

            foreach (FencePlan fence in _plan.Fences) {
                _yards.AddFence(fence, GetStyle(fence.Owner).Fence);
            }

            foreach (FurniturePlan item in _plan.Objects) {
                Spawn(item, Vector2Int.zero);
            }

            MoveCreatures();
        }

        public void SpawnOverNetwork() {
            foreach (NetworkObject networkObject in _root.GetComponentsInChildren<NetworkObject>()) {
                networkObject.enabled = true;
                networkObject.Spawn(true);
            }
        }

        // Случайные цветы и камни стоят ровно по клеткам и не знают о заборах и дорожках
        public void TidyDecor() {
            HashSet<Vector2Int> built = GetBuiltCells();
            System.Random random = new(_plan.StartHouse.Position.x);
            foreach (RandomDecorObject decor in Object.FindObjectsByType<RandomDecorObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                SpriteRenderer renderer = decor.GetComponentInChildren<SpriteRenderer>();
                string sprite = renderer.sprite == null ? "" : renderer.sprite.name;
                bool isUnwanted = UnwantedDecor.Any(sprite.StartsWith) || sprite.StartsWith(TallGrass) && !random.Chance(TallGrassChance);
                if (isUnwanted || built.Contains(Vector2Int.RoundToInt(decor.transform.position))) {
                    Object.Destroy(decor.gameObject);
                    continue;
                }

                decor.transform.position += new Vector3(random.Range(-DecorShift, DecorShift), random.Range(-DecorShift, DecorShift)) / 32f;
                renderer.flipX = random.Chance(0.5f);
            }
        }

        // Всё построенное и по клетке вокруг
        private HashSet<Vector2Int> GetBuiltCells() {
            IEnumerable<RectInt> areas = _plan.Sidewalks.Concat(_plan.Fences.Select(f => f.Area))
                .Concat(_plan.Houses.Select(h => h.Area)).Concat(_plan.Objects.Select(o => o.Footprint)).Append(_plan.Road);
            HashSet<Vector2Int> cells = new();
            foreach (RectInt area in areas) {
                cells.UnionWith(new RectInt(area.position - Vector2Int.one, area.size + Vector2Int.one * 2).GetCells());
            }

            return cells;
        }

        private void ClearCity() {
            // DestroyImmediate: карта проходимости строится в этом же кадре
            foreach (GridObject cityObject in Object.FindObjectsByType<GridObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (cityObject != null && cityObject.GetComponentInParent<Tilemap>(true) == null) {
                    Object.DestroyImmediate(cityObject.gameObject);
                }
            }

            foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                tilemap.ClearAllTiles();
            }
        }

        private void DrawStreet() {
            Fill(_tilemaps[TilemapType.Grass], _plan.Area.GetCells(), _config.Grass);
            Fill(_tilemaps[TilemapType.Sidewalk], _plan.Sidewalks.SelectMany(s => s.GetCells()), _config.Sidewalk);

            Tilemap road = _grid.Find(RoadTilemap).GetComponent<Tilemap>();
            int middle = (_plan.Road.yMin + _plan.Road.yMax - 1) / 2;
            Fill(road, _plan.Road.GetCells(), _config.Road);
            Fill(road, _plan.Road.GetCells().Where(c => c.y == middle), _config.RoadMarking);
            Fill(road, _plan.Crossings.SelectMany(c => c.GetCells()), _config.Crossing);
        }

        private HouseStyle GetStyle(PlacedHouse house) => _config.Styles[house.StyleNumber % _config.Styles.Count];

        private void DrawHouse(PlacedHouse house) {
            HousePlan plan = house.Plan;
            // Под внутренними стенами тоже пол: у срезанной стены виден её низ
            List<Vector2Int> floor = plan.Rooms.SelectMany(r => r.Cells)
                .Concat(plan.Passages.SelectMany(p => p.Area.GetCells()))
                .Concat(plan.Walls.Where(w => new RectInt(w - Vector2Int.one, Vector2Int.one * 3).GetCells().All(plan.IsInside)))
                .ToList();
            Fill(_tilemaps[TilemapType.Floor], floor.Select(c => c + house.Position), _config.Floor);

            ILookup<bool, Vector2Int> walls = plan.Walls.ToLookup(c => !plan.IsInside(c + Vector2Int.down), c => c + house.Position);
            Fill(_tilemaps[TilemapType.Other], walls[true], _config.StreetWall);
            Fill(_tilemaps[TilemapType.Other], walls[false], _config.InnerWall);

            // Над проёмом стена продолжается
            ILookup<bool, Vector2Int> lintels = plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())
                .ToLookup(c => !plan.IsInside(c + Vector2Int.down), c => c + house.Position);
            Fill(_tilemaps[TilemapType.Other], lintels[true], _config.StreetLintel);
            Fill(_tilemaps[TilemapType.Other], lintels[false], _config.InnerLintel);

            HouseStyle style = GetStyle(house);
            LayFloors(house, style, floor);
            HangWallpapers(house, style);
            _yards.AddRoofs(house, style);
            _yards.SetOnGround(house);
            foreach (PassagePlan entrance in plan.Passages.Where(p => p.IsEntrance)) {
                _yards.AddPorch(house, entrance, style);
            }

            foreach (PassagePlan door in plan.Passages.Where(p => p.HasDoor)) {
                Spawn(new FurniturePlan { Type = FurnitureType.Door, Position = door.Area.position }, house.Position);
                SpawnDecor(_config.DoorFrame, door.Area.position + house.Position);
            }

            foreach (WindowPlan window in plan.Windows) {
                SpawnWindow(window, window.Position + house.Position, style);
            }

            foreach (WallItemPlan item in plan.WallItems) {
                SpawnDecor(_config.WallItems[item.Type], item.Position + house.Position, style.GetWallItem(item.Type));
            }

            foreach (FurniturePlan item in plan.Furniture) {
                Spawn(item, house.Position, style);
            }
        }

        private void LayFloors(PlacedHouse house, HouseStyle style, IEnumerable<Vector2Int> cells) {
            foreach (Vector2Int cell in cells) {
                RoomPlan room = house.Plan.GetRoom(cell);
                TileBase floor = room == null ? style.DefaultFloor : style.GetFloor(room.Type);
                if (floor != null) {
                    _houseFloors.SetTile((Vector3Int)(cell + house.Position), floor);
                }
            }
        }

        // Стена видна из комнаты, которая перед ней, а наружная — с улицы
        private void HangWallpapers(PlacedHouse house, HouseStyle style) {
            HousePlan plan = house.Plan;
            HashSet<Vector2Int> lintels = plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells()).ToHashSet();
            foreach (Vector2Int cell in plan.Walls.Concat(lintels)) {
                Vector2Int front = cell + Vector2Int.down;
                if (!plan.IsInside(front)) {
                    HangWallpaper(style.Facade, cell, house, lintels.Contains(cell));
                    continue;
                }

                if (!plan.IsFloor(front)) {
                    continue;
                }

                // Перед стеной может быть проём, тогда обои те же, что рядом с ним
                RoomPlan room = plan.GetRoom(front) ?? plan.GetRoom(front + Vector2Int.left) ?? plan.GetRoom(front + Vector2Int.right);
                HangWallpaper(room == null ? null : style.GetWallpaper(room.Type), cell, house, lintels.Contains(cell));
            }
        }

        private void HangWallpaper(Wallpaper wallpaper, Vector2Int cell, PlacedHouse house, bool isLintel) {
            if (wallpaper != null) {
                _wallpapers.SetTile((Vector3Int)(cell + house.Position), isLintel ? wallpaper.Lintel : wallpaper.Wall);
            }
        }

        // Общий пол рисует доски поверх любого тайла, поэтому у полов в домах свой слой
        private Tilemap CreateTilemap(string name, TilemapType like) {
            Transform existing = _grid.Find(name);
            if (existing != null) {
                Object.DestroyImmediate(existing.gameObject);
            }

            Tilemap tilemap = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
            tilemap.transform.SetParent(_grid, false);
            tilemap.tileAnchor = _tilemaps[like].tileAnchor;
            tilemap.GetComponent<TilemapRenderer>().sharedMaterial = _config.TileMaterial;
            return tilemap;
        }

        private Tilemap CreateWallpapers() {
            Tilemap tilemap = CreateTilemap("Wallpapers", TilemapType.Other);
            tilemap.gameObject.AddComponent<WallCover>();
            // Чуть ближе к камере, чем стена, но дальше, чем окна и двери
            tilemap.transform.localPosition = Vector3.down * WallpaperShift;
            TilemapRenderer walls = _tilemaps[TilemapType.Other].GetComponent<TilemapRenderer>();
            TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
            renderer.mode = walls.mode;
            renderer.sortingLayerID = walls.sortingLayerID;
            renderer.sortingOrder = walls.sortingOrder;
            // Стёкла окон прозрачные: в этих местах стены нет
            walls.maskInteraction = renderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            return tilemap;
        }

        private static void Fill(Tilemap tilemap, IEnumerable<Vector2Int> cells, TileBase tile) {
            Vector3Int[] positions = cells.Distinct().Select(c => (Vector3Int)c).ToArray();
            TileBase[] tiles = new TileBase[positions.Length];
            System.Array.Fill(tiles, tile);
            tilemap.SetTiles(positions, tiles);
        }

        private void Spawn(FurniturePlan item, Vector2Int offset, HouseStyle style = null) {
            GridObject prefab = _config.Prefabs[item.Type];
            Vector2Int position = item.Position + offset;
            GridObject spawned = Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
            FurnitureShape shape = FurnitureShapes.Get(item.Type);
            if (!spawned.BlocksView) {
                spawned.SetFootprint(new RectInt(0, shape.FootprintOffset, shape.Width, shape.Depth));
            }

            // Пока сцена загружается, сеть приняла бы включённый объект за расставленный в самой сцене
            if (spawned.TryGetComponent(out NetworkObject networkObject)) {
                networkObject.enabled = false;
            }

            if (style != null) {
                FurnitureView.SetSprite(spawned, style.GetFurniture(item.Type));
            }

            if (item.Type == FurnitureType.FlowerBed) {
                FurnitureView.SetSprite(spawned, _config.FlowerBeds[(position.x & int.MaxValue) % _config.FlowerBeds.Count]);
            }

            FurnitureView.Align(spawned, item, shape.Width);
        }

        private void SpawnWindow(WindowPlan window, Vector2Int position, HouseStyle style) {
            // Задёрнутые шторы закрывают окно целиком, поэтому стоят вместо него
            if (window.Curtains == CurtainsType.Closed) {
                SpawnDecor(_config.ClosedCurtains, position, style.ClosedCurtains);
                return;
            }

            SpawnDecor(window.IsSeenFromOutside ? _config.StreetWindow : _config.InnerWindow, position);
            if (window.Curtains == CurtainsType.Open) {
                SpawnDecor(_config.OpenCurtains, position, style.OpenCurtains);
            }
        }

        private void SpawnDecor(WallDecor prefab, Vector2Int position, Sprite sprite = null) {
            WallDecor decor = Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
            FurnitureView.SetSprite(decor, sprite);
        }

        private void MoveCreatures() {
            PlacedHouse start = _plan.StartHouse;
            HashSet<Vector2Int> furniture = start.Plan.Furniture.SelectMany(f => f.Footprint.GetCells()).ToHashSet();
            RoomPlan room = start.Plan.Rooms.Find(r => r.Type == RoomType.LivingRoom);
            Vector2 center = room.Bounds.center;
            List<Vector2Int> free = room.Cells
                .Where(c => !furniture.Contains(c))
                .OrderBy(c => (c - center).sqrMagnitude)
                .ToList();

            // Через клетку, чтобы не стояли вплотную
            List<Vector2Int> places = free.Where(c => (c.x + c.y) % 2 == 0).Concat(free).ToList();
            AI.Settler[] settlers = Object.FindObjectsByType<AI.Settler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < settlers.Length; i++) {
                settlers[i].transform.position = ToWorld(places[i] + start.Position);
            }

            foreach (AI.Zombie zombie in Object.FindObjectsByType<AI.Zombie>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                zombie.transform.position = ToWorld(new Vector2Int((int)start.Area.center.x + ZombieDistance, _plan.Road.yMax + 1));
            }

            Transform camera = Camera.main!.transform;
            camera.position = new Vector3(start.Position.x + center.x, start.Position.y + center.y, camera.position.z);
        }

        private static Vector3 ToWorld(Vector2Int cell) => new(cell.x, cell.y);
    }
}
