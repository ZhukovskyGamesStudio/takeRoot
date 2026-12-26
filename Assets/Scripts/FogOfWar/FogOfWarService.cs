using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;
using Object = UnityEngine.Object;

public class FogOfWarService : IFogOfWarService, IUpdatable {
    // Туман рисуется в полклетках: его край проходит по самой стене и не открывает то, что за ней
    public const int TILES_PER_CELL = 2;

    private readonly IUpdateService _updateService;
    private readonly ISettlersService _settlersService;
    private readonly INetworkService _networkService;
    private readonly IGridService _grid;
    private readonly WallsView _walls;
    private readonly WallDecorsView _wallDecors;
    private readonly DoorsView _doors = new();
    private readonly RoofsView _roofs = new();
    private readonly ICameraMovementService _camera;
    private FogOfWarConfig _config;

    private readonly FogLayerView _blackFog, _greyFog;

    private static readonly HashSet<Vector2Int> NoCells = new();

    private float _cooldown;
    private readonly IDisposable _raceSubscription, _zoomSubscription;

    public FogOfWarService(IConfigsProvider configsProvider, IUpdateService updateService, ISettlersService settlersService,
        INetworkService networkService, IGridService grid, ICameraMovementService camera) {
        _updateService = updateService;
        _settlersService = settlersService;
        _networkService = networkService;
        _grid = grid;
        _camera = camera;
        _config = configsProvider.FogOfWarConfig;
        var tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _blackFog = new FogLayerView(tilemaps.First(t => t.Type == TilemapType.FogOfWarBlack).Tilemap, _config.FogMaterial, _config.MapRect);
        _greyFog = new FogLayerView(tilemaps.First(t => t.Type == TilemapType.FogOfWarGrey).Tilemap, _config.FogMaterial, _config.MapRect);
        _walls = new WallsView(_config.WallTiles);
        _wallDecors = new WallDecorsView(_walls);
        _updateService.Register(this);

        _openedCellsD[Race.Robots] = new HashSet<Vector2Int>();
        _openedCellsD[Race.Plants] = new HashSet<Vector2Int>();

        _grid.OnObstaclesChanged += OnObstaclesChanged;
        UpdateVisibleCells();
        _raceSubscription = _networkService.MyRace.Skip(1).Subscribe(_ => ShowFogOfCurrentPlayer());
        _zoomSubscription = _camera.IsFar.Skip(1).Subscribe(_ => RedrawFog());
    }

    private readonly HashSet<Vector2Int> _blockingViews = new();

    private bool _areBlockingViewsOutdated = true;

    private readonly Dictionary<Race, HashSet<Vector2Int>> _openedCellsD = new();

    private static readonly Vector2Int ClimberArea = new(5, 6);
    private HashSet<Vector2Int> _visibleCells = new();

    // Поднимающийся по лестнице нарисован поверх соседней комнаты: туман с этого места убираем, но комнату не открываем
    private HashSet<Vector2Int> _climberCells = new();

    private HashSet<Vector2Int> _openedCells => _openedCellsD[_networkService.MyRace.Value];

    // У каждой расы своя разведка, поэтому при смене игрока карта открывается заново
    private void ShowFogOfCurrentPlayer() {
        _visibleCells.Clear();
        UpdateVisibleCells();
        RedrawFog();
    }

    public event Action OnWallsChanged;

    public bool IsWallFull(Vector2Int cell) => _walls.IsFull(cell);

    public IEnumerable<Rect> OpaqueRoofs => _roofs.OpaqueCovers;

    public bool IsOpened(Vector2Int cell) {
        return _openedCells.Contains(cell);
    }

    public bool IsOpened(Vector3Int cell) {
        return _openedCells.Contains(new Vector2Int(cell.x, cell.y));
    }

    private void OnObstaclesChanged() {
        _areBlockingViewsOutdated = true;
    }

    private void FindAllBlockingViews() {
        _areBlockingViewsOutdated = false;
        _blockingViews.Clear();
        foreach (GridObject obstacle in _grid.Obstacles) {
            if (!obstacle.BlocksView) {
                continue;
            }

            // Спрайт двери выше стены, но проём закрывает только нижний ряд клеток
            for (int x = 0; x < obstacle.SizeX; x++) {
                _blockingViews.Add(new Vector2Int(obstacle.X + x, obstacle.Y));
            }
        }

        _doors.SetObstacles(_grid.Obstacles);
    }

    // Видно всё, что видит хотя бы один свой поселенец
    private void UpdateVisibleCells() {
        if (AdminManager.IsUnfogingDisabled) {
            return;
        }

        bool isMapChanged = _areBlockingViewsOutdated;
        if (isMapChanged) {
            FindAllBlockingViews();
            _walls.FindWalls();
            _wallDecors.FindDecors();
            _roofs.FindRoofs();
        }

        // В соло второй игрок продолжает разведку, пока играют за первого
        if (AdminManager.IsFakeOnline) {
            Race otherRace = _networkService.MyRace.Value.GetOther();
            _openedCellsD[otherRace].UnionWith(GetCellsVisibleTo(otherRace));
        }

        HashSet<Vector2Int> visible = GetCellsVisibleTo(_networkService.MyRace.Value);

        HashSet<Vector2Int> climbers = GetCellsOfClimbers();
        if (!isMapChanged && visible.SetEquals(_visibleCells) && climbers.SetEquals(_climberCells)) {
            return;
        }

        _visibleCells = visible;
        _climberCells = climbers;
        _openedCells.UnionWith(visible);
        RedrawFog();
        if (isMapChanged) {
            OnWallsChanged?.Invoke();
        }
    }

    private HashSet<Vector2Int> GetCellsVisibleTo(Race race) {
        HashSet<Vector2Int> visible = new();
        foreach (AI.Settler settler in _settlersService.MySettlers(race)) {
            AddCellsVisibleFrom(settler.PosOnGrid, _config.ViewRadius, visible);
        }

        AddWallsNearSeenFloor(visible);
        return visible;
    }

    private HashSet<Vector2Int> GetCellsOfClimbers() {
        HashSet<Vector2Int> cells = new();
        foreach (AI.Settler settler in _settlersService.MySettlers(_networkService.MyRace.Value)) {
            Vector2Int drawn = Vector2Int.RoundToInt(settler.transform.position);
            if ((drawn - settler.PosOnGrid).sqrMagnitude > 2) {
                cells.UnionWith(new RectInt(drawn - ClimberArea / 2, ClimberArea).GetCells());
            }
        }

        return cells;
    }

    // Луч вдоль стены упирается в неё раньше дальних клеток, и туман ложился бы на стену рваными кусками
    private void AddWallsNearSeenFloor(HashSet<Vector2Int> visible) {
        foreach (Vector2Int cell in visible.Where(c => !_blockingViews.Contains(c)).ToList()) {
            for (int x = -1; x <= 1; x++) {
                for (int y = -1; y <= 1; y++) {
                    Vector2Int neighbor = cell + new Vector2Int(x, y);
                    if (_blockingViews.Contains(neighbor)) {
                        visible.Add(neighbor);
                    }
                }
            }
        }
    }

    private void RedrawFog() {
        bool isFar = _camera.IsFar.Value;
        List<Vector2Int> settlers = _settlersService.MySettlers(_networkService.MyRace.Value).Select(s => s.PosOnGrid).ToList();
        bool areRoofsChanged = _roofs.UpdateTransparency(_openedCells, _blockingViews, settlers, isFar);
        // Издали улицу видно целиком: дома закрыты, а внутрь смотрят вблизи
        if (_walls.UpdateTiles(_openedCells, c => isFar && !_roofs.IsWallHidden(c)) || areRoofsChanged) {
            OnWallsChanged?.Invoke();
        }

        _wallDecors.UpdateTransparency();
        _doors.UpdateTransparency(isFar ? NoCells : _openedCells, _blockingViews);
        List<RectInt> upperStoreys = _roofs.OpenedUpperStoreys.ToList();
        HashSet<Vector2Int> climberTiles = GetInnerTiles(_climberCells);
        _greyFog.Draw(Join(GetClearTiles(_visibleCells), climberTiles), upperStoreys);
        _blackFog.Draw(Join(GetClearTiles(_openedCells), climberTiles), upperStoreys);
    }

    private static HashSet<Vector2Int> Join(HashSet<Vector2Int> tiles, HashSet<Vector2Int> added) {
        tiles.UnionWith(added);
        return tiles;
    }

    private HashSet<Vector2Int> GetClearTiles(HashSet<Vector2Int> seen) {
        HashSet<Vector2Int> clearCells = new(seen);
        clearCells.UnionWith(_walls.CellsCoveredByWalls(seen));
        clearCells.UnionWith(_doors.CellsCoveredByDoors(seen));
        clearCells.UnionWith(_roofs.CellsCoveredByRoofs(seen));
        return GetInnerTiles(clearCells);
    }

    // Край тумана размыт и колышется, поэтому на границе оставляем под него полклетки
    private static HashSet<Vector2Int> GetInnerTiles(HashSet<Vector2Int> cells) {
        HashSet<Vector2Int> tiles = new();
        foreach (Vector2Int cell in cells) {
            for (int x = 0; x < TILES_PER_CELL; x++) {
                for (int y = 0; y < TILES_PER_CELL; y++) {
                    Vector2Int horizontal = x == 0 ? Vector2Int.left : Vector2Int.right;
                    Vector2Int vertical = y == 0 ? Vector2Int.down : Vector2Int.up;
                    if (cells.Contains(cell + horizontal) && cells.Contains(cell + vertical) && cells.Contains(cell + horizontal + vertical)) {
                        tiles.Add(cell * TILES_PER_CELL + new Vector2Int(x, y));
                    }
                }
            }
        }

        return tiles;
    }

    private void AddCellsVisibleFrom(Vector2Int from, int radius, HashSet<Vector2Int> visible) {
        for (int i = -radius; i <= radius; i++) {
            for (int j = -radius; j <= radius; j++) {
                Vector2Int cell = new(from.x + i, from.y + j);
                if ((cell - from).sqrMagnitude <= radius * radius && LineOfViewAlgorithm.CanSee(from, cell, _blockingViews)) {
                    visible.Add(cell);
                }
            }
        }
    }

    private void OpenAround(Vector2Int tile, int updateRadius, float viewRadius) {
        float sqrViewRadius = viewRadius * viewRadius;

        for (int i = -updateRadius; i <= updateRadius; i++) {
            for (int j = -updateRadius; j <= updateRadius; j++) {
                Vector2Int tileCoord = new(tile.x + i, tile.y + j);
                if ((tileCoord - tile).sqrMagnitude > sqrViewRadius) {
                    continue;
                }

                if (_openedCells.Contains(tileCoord)) {
                    continue;
                }

                if (!LineOfViewAlgorithm.CanSee(tile, tileCoord, _blockingViews)) {
                    continue;
                }

                _openedCells.Add(tileCoord);
            }
        }

        RedrawFog();
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _zoomSubscription.Dispose();
        _grid.OnObstaclesChanged -= OnObstaclesChanged;
        _updateService.Unregister(this);
    }

    public void Update() {
        _greyFog.Animate();
        _blackFog.Animate();
        _doors.Animate();
        _wallDecors.Animate();
        _roofs.Animate();
        _cooldown += Time.deltaTime;

        if (_cooldown >= _config.UpdateFogCooldown) {
            _cooldown = 0;
            UpdateVisibleCells();
        }

        if (AdminManager.FogHControls) {
            if (Input.GetKey(KeyCode.H)) {
                if (Input.GetMouseButton(0)) {
                    Vector2 pos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                    Vector2Int coord = new(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y));
                    OpenAround(coord, 3, 0.9f);
                }

                if (Input.GetKeyDown(KeyCode.Space)) {
                    _openedCellsD[Race.Robots] = new HashSet<Vector2Int>();
                    _openedCellsD[Race.Plants] = new HashSet<Vector2Int>();
                    _visibleCells.Clear();
                    RedrawFog();
                }
            }
        }
    }
}