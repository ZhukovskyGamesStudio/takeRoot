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
        private const int BathroomFloorOrder = -95;
        private const int ZombieDistance = 45;

        private readonly LevelGenerationConfig _config;
        private readonly StreetPlan _plan;
        private readonly Dictionary<TilemapType, Tilemap> _tilemaps;
        private readonly Transform _grid;
        private readonly Transform _root;

        public StreetBuilder(LevelGenerationConfig config, StreetPlan plan) {
            _config = config;
            _plan = plan;
            _tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.IsMain)
                .ToDictionary(t => t.Type, t => t.Tilemap != null ? t.Tilemap : t.GetComponent<Tilemap>());
            _grid = _tilemaps[TilemapType.Grass].transform.parent;
            _root = new GameObject("Street").transform;
        }

        public void Build() {
            ClearCity();
            DrawStreet();
            foreach (PlacedHouse house in _plan.Houses) {
                DrawHouse(house);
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

        private void DrawHouse(PlacedHouse house) {
            HousePlan plan = house.Plan;
            // Под внутренними стенами тоже пол: у срезанной стены виден её низ
            IEnumerable<Vector2Int> floor = plan.Rooms.SelectMany(r => r.Cells)
                .Concat(plan.Passages.SelectMany(p => p.Area.GetCells()))
                .Concat(plan.Walls.Where(w => new RectInt(w - Vector2Int.one, Vector2Int.one * 3).GetCells().All(plan.IsInside)));
            Fill(_tilemaps[TilemapType.Floor], floor.Select(c => c + house.Position), _config.Floor);

            ILookup<bool, Vector2Int> walls = plan.Walls.ToLookup(c => !plan.IsInside(c + Vector2Int.down), c => c + house.Position);
            Fill(_tilemaps[TilemapType.Other], walls[true], _config.StreetWall);
            Fill(_tilemaps[TilemapType.Other], walls[false], _config.InnerWall);

            // Над проёмом стена продолжается
            ILookup<bool, Vector2Int> lintels = plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())
                .ToLookup(c => !plan.IsInside(c + Vector2Int.down), c => c + house.Position);
            Fill(_tilemaps[TilemapType.Other], lintels[true], _config.StreetLintel);
            Fill(_tilemaps[TilemapType.Other], lintels[false], _config.InnerLintel);

            Tilemap bathroomFloor = GetBathroomFloor();
            foreach (Vector2Int cell in plan.Rooms.Where(r => r.Type == RoomType.Bathroom).SelectMany(r => r.Cells)) {
                Vector2Int position = cell + house.Position;
                int tile = (position.y & 1) * 2 + (position.x & 1);
                bathroomFloor.SetTile((Vector3Int)position, _config.BathroomTiles[tile]);
            }

            foreach (PassagePlan door in plan.Passages.Where(p => p.HasDoor)) {
                Spawn(new FurniturePlan { Type = FurnitureType.Door, Position = door.Area.position }, house.Position);
                SpawnDecor(_config.DoorFrame, door.Area.position + house.Position);
            }

            foreach (WindowPlan window in plan.Windows) {
                SpawnWindow(window, window.Position + house.Position);
            }

            foreach (FurniturePlan item in plan.Furniture) {
                Spawn(item, house.Position);
            }
        }

        // Общий пол рисует доски поверх любого тайла, поэтому у плитки свой слой
        private Tilemap GetBathroomFloor() {
            const string name = "BathroomFloor";
            Transform existing = _grid.Find(name);
            if (existing != null) {
                return existing.GetComponent<Tilemap>();
            }

            Tilemap tilemap = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
            tilemap.transform.SetParent(_grid, false);
            tilemap.tileAnchor = _tilemaps[TilemapType.Floor].tileAnchor;
            TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = _config.TileMaterial;
            renderer.sortingOrder = BathroomFloorOrder;
            return tilemap;
        }

        private static void Fill(Tilemap tilemap, IEnumerable<Vector2Int> cells, TileBase tile) {
            Vector3Int[] positions = cells.Distinct().Select(c => (Vector3Int)c).ToArray();
            TileBase[] tiles = new TileBase[positions.Length];
            System.Array.Fill(tiles, tile);
            tilemap.SetTiles(positions, tiles);
        }

        private void Spawn(FurniturePlan item, Vector2Int offset) {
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

            FurnitureView.Align(spawned, item, shape.Width);
        }

        private void SpawnWindow(WindowPlan window, Vector2Int position) {
            // Задёрнутые шторы закрывают окно целиком, поэтому стоят вместо него
            if (window.Curtains == CurtainsType.Closed) {
                SpawnDecor(_config.ClosedCurtains, position);
                return;
            }

            SpawnDecor(window.IsSeenFromOutside ? _config.StreetWindow : _config.InnerWindow, position);
            if (window.Curtains == CurtainsType.Open) {
                SpawnDecor(_config.OpenCurtains, position);
            }
        }

        private void SpawnDecor(WallDecor prefab, Vector2Int position) {
            Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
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
