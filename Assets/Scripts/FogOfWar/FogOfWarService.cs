using System;
using System.Collections.Generic;
using System.Linq;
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
    private FogOfWarConfig _config;

    private readonly FogLayerView _blackFog, _greyFog;

    private float _cooldown;
    private readonly IDisposable _raceSubscription;

    public FogOfWarService(IConfigsProvider configsProvider, IUpdateService updateService, ISettlersService settlersService,
        INetworkService networkService, IGridService grid) {
        _updateService = updateService;
        _settlersService = settlersService;
        _networkService = networkService;
        _grid = grid;
        _config = configsProvider.FogOfWarConfig;
        var tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _blackFog = new FogLayerView(tilemaps.First(t => t.Type == TilemapType.FogOfWarBlack).Tilemap, _config.FogMaterial, _config.FogRect);
        _greyFog = new FogLayerView(tilemaps.First(t => t.Type == TilemapType.FogOfWarGrey).Tilemap, _config.FogMaterial, _config.FogRect);
        _walls = new WallsView(_config.WallTiles);
        _updateService.Register(this);

        _openedCellsD[Race.Robots] = new HashSet<Vector2Int>();
        _openedCellsD[Race.Plants] = new HashSet<Vector2Int>();

        _grid.OnObstaclesChanged += OnObstaclesChanged;
        UpdateVisibleCells();
        _raceSubscription = _networkService.MyRace.Skip(1).Subscribe(_ => ShowFogOfCurrentPlayer());
    }

    private readonly HashSet<Vector2Int> _blockingViews = new();

    // Сколько клеток закрывает по высоте спрайт двери, стоящей в клетке
    private readonly Dictionary<Vector2Int, int> _doorHeights = new();
    private bool _areBlockingViewsOutdated = true;

    private readonly Dictionary<Race, HashSet<Vector2Int>> _openedCellsD = new();

    private HashSet<Vector2Int> _visibleCells = new();

    private HashSet<Vector2Int> _openedCells => _openedCellsD[_networkService.MyRace.Value];

    // У каждой расы своя разведка, поэтому при смене игрока карта открывается заново
    private void ShowFogOfCurrentPlayer() {
        _visibleCells.Clear();
        UpdateVisibleCells();
        RedrawFog();
    }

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
        _doorHeights.Clear();
        foreach (GridObject obstacle in _grid.Obstacles) {
            if (!obstacle.BlocksView) {
                continue;
            }

            // Спрайт двери выше стены, но проём закрывает только нижний ряд клеток
            for (int x = 0; x < obstacle.SizeX; x++) {
                Vector2Int cell = new(obstacle.X + x, obstacle.Y);
                _blockingViews.Add(cell);
                if (obstacle.SizeY > 1) {
                    _doorHeights[cell] = obstacle.SizeY;
                }
            }
        }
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
        }

        // В соло второй игрок продолжает разведку, пока играют за первого
        if (AdminManager.IsFakeOnline) {
            Race otherRace = _networkService.MyRace.Value.GetOther();
            _openedCellsD[otherRace].UnionWith(GetCellsVisibleTo(otherRace));
        }

        HashSet<Vector2Int> visible = GetCellsVisibleTo(_networkService.MyRace.Value);

        if (!isMapChanged && visible.SetEquals(_visibleCells)) {
            return;
        }

        _visibleCells = visible;
        _openedCells.UnionWith(visible);
        RedrawFog();
    }

    private HashSet<Vector2Int> GetCellsVisibleTo(Race race) {
        HashSet<Vector2Int> visible = new();
        foreach (AI.Settler settler in _settlersService.MySettlers(race)) {
            AddCellsVisibleFrom(settler.PosOnGrid, _config.ViewRadius, visible);
        }

        AddWallsNearSeenFloor(visible);
        return visible;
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
        _walls.UpdateTiles(_openedCells);
        _greyFog.Draw(GetClearTiles(_visibleCells));
        _blackFog.Draw(GetClearTiles(_openedCells));
    }

    private HashSet<Vector2Int> GetClearTiles(HashSet<Vector2Int> seen) {
        HashSet<Vector2Int> clearCells = new(seen);
        clearCells.UnionWith(_walls.CellsCoveredByWalls(seen));
        clearCells.UnionWith(CellsCoveredByDoors(seen));
        return GetInnerTiles(clearCells);
    }

    private IEnumerable<Vector2Int> CellsCoveredByDoors(HashSet<Vector2Int> seen) {
        foreach ((Vector2Int cell, int height) in _doorHeights) {
            if (!seen.Contains(cell)) {
                continue;
            }

            for (int i = 1; i < height; i++) {
                yield return cell + Vector2Int.up * i;
            }
        }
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
        _grid.OnObstaclesChanged -= OnObstaclesChanged;
        _updateService.Unregister(this);
    }

    public void Update() {
        _greyFog.Animate();
        _blackFog.Animate();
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