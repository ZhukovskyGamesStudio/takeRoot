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

    // Туман разведанного в подвале слабее: там и без него темно
    private const float GreyFogInBasement = 0.55f;

    private readonly IUpdateService _updateService;
    private readonly ISettlersService _settlersService;
    private readonly INetworkService _networkService;
    private readonly IGridService _grid;
    private readonly WallsView _walls;
    private readonly WallDecorsView _wallDecors;
    private readonly PipesFadingView _pipes;
    private readonly DoorsView _doors;
    private readonly RoofsView _roofs = new();
    private readonly BasementsView _basements = new();
    private readonly ICameraMovementService _camera;
    private FogOfWarConfig _config;

    private readonly FogLayerView _blackFog, _greyFog;
    private readonly CellMask _clearMask, _climberMask;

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
        _clearMask = new CellMask(_config.MapRect);
        _climberMask = new CellMask(_config.MapRect);
        _walls = new WallsView(_config.WallTiles, c => Storeys.IsUnderground(c.y) && !_grid.OnMap(new Vector3(c.x, c.y)));
        _doors = new DoorsView(_walls);
        _wallDecors = new WallDecorsView(_walls);
        _pipes = new PipesFadingView(_walls);
        _updateService.Register(this);

        _openedCellsD[Race.Robots] = new HashSet<Vector2Int>();
        _openedCellsD[Race.Plants] = new HashSet<Vector2Int>();

        _grid.OnObstaclesChanged += OnObstaclesChanged;
        UpdateVisibleCells();
        _raceSubscription = _networkService.MyRace.Skip(1).Subscribe(_ => ShowFogOfCurrentPlayer());
        _zoomSubscription = _camera.IsFar.Skip(1).Subscribe(_ => RedrawFog());
    }

    private readonly HashSet<Vector2Int> _blockingViews = new();

    // Что видно с клетки, не меняется, пока стоят те же стены и двери, а ходят поселенцы по одним и тем же местам
    private readonly Dictionary<Vector2Int, HashSet<Vector2Int>> _viewsFrom = new();

    private bool _areObstaclesOutdated = true, _areDecorsOutdated = true;

    private readonly Dictionary<Race, HashSet<Vector2Int>> _openedCellsD = new();

    // Пока не разведали нового, срез стен и чёрный туман остаются прежними, сколько бы поселенцы ни ходили
    private (HashSet<Vector2Int> opened, int count, bool isFar, int map) _drawnState;
    private int _mapVersion;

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

    public IEnumerable<Rect> ClosedBasements => _basements.Closed;

    public bool IsOpened(Vector2Int cell) {
        return _openedCells.Contains(cell);
    }

    public bool IsOpened(Vector3Int cell) {
        return _openedCells.Contains(new Vector2Int(cell.x, cell.y));
    }

    public bool IsExplored(Race race, Vector2Int cell) => _openedCellsD[race].Contains(cell);

    public void RefreshDecors() {
        _areDecorsOutdated = true;
    }

    private void OnObstaclesChanged() {
        _areObstaclesOutdated = true;
    }

    // Возвращает, поменялось ли то, что закрывает обзор. Мебель его не закрывает
    private bool FindAllBlockingViews() {
        HashSet<Vector2Int> old = new(_blockingViews);
        _blockingViews.Clear();
        _blockingViews.UnionWith(_grid.Walls);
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
        return !old.SetEquals(_blockingViews);
    }

    // Видно всё, что видит хотя бы один свой поселенец
    private void UpdateVisibleCells() {
        if (AdminManager.IsUnfogingDisabled) {
            return;
        }

        // Мебель разбирают и ставят постоянно, а она обзор не закрывает: искать по всей сцене стены и крыши ради неё незачем
        bool areViewsChanged = _areObstaclesOutdated && FindAllBlockingViews(), isMapChanged = areViewsChanged || _areDecorsOutdated;
        _areObstaclesOutdated = _areDecorsOutdated = false;
        if (areViewsChanged) {
            _viewsFrom.Clear();
            _walls.FindWalls();
        }

        if (isMapChanged) {
            _mapVersion++;
            _wallDecors.FindDecors();
            _pipes.FindPipes();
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
            visible.UnionWith(GetCellsVisibleFrom(settler.PosOnGrid));
        }

        return visible;
    }

    private HashSet<Vector2Int> GetCellsVisibleFrom(Vector2Int cell) {
        if (!_viewsFrom.TryGetValue(cell, out HashSet<Vector2Int> visible)) {
            visible = _viewsFrom[cell] = new HashSet<Vector2Int>();
            AddCellsVisibleFrom(cell, _config.ViewRadius, visible);
            AddWallsNearSeenFloor(visible);
        }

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
        bool areBasementsChanged = _basements.UpdateOpened(_openedCells, _climberCells);
        (HashSet<Vector2Int>, int, bool, int) state = (_openedCells, _openedCells.Count, isFar, _mapVersion);
        bool isExploredChanged = !state.Equals(_drawnState);
        _drawnState = state;
        // Срез стен зависит и от того, какие крыши и подвалы открыты
        bool areWallsOutdated = isExploredChanged || areRoofsChanged || areBasementsChanged;
        // Издали улицу видно целиком: дома закрыты, а внутрь смотрят вблизи. Подвалы видны и издали
        if (areWallsOutdated && _walls.UpdateTiles(_openedCells, c => isFar && !Storeys.IsUnderground(c.y) && !_roofs.IsWallHidden(c)) || areRoofsChanged || areBasementsChanged) {
            OnWallsChanged?.Invoke();
        }

        _wallDecors.UpdateTransparency(settlers);
        _pipes.UpdateTransparency(settlers);
        if (areWallsOutdated) {
            _doors.UpdateTransparency(_openedCells, _blockingViews, isFar);
        }

        List<RectInt> foggedAreas = _roofs.OpenedUpperStoreys.Concat(_basements.Opened).ToList();
        bool areClimbersChanged = _climberCells.Count > 0 || !_climberMask.IsEmpty;
        _climberMask.Clear();
        _climberMask.Add(_climberCells);
        _greyFog.Draw(GetClearCells(_visibleCells), _climberMask, foggedAreas);
        if (areWallsOutdated || areClimbersChanged) {
            _blackFog.Draw(GetClearCells(_openedCells), _climberMask, foggedAreas);
        }
    }

    private CellMask GetClearCells(HashSet<Vector2Int> seen) {
        _clearMask.Clear();
        _clearMask.Add(seen);
        _clearMask.Add(_walls.CellsCoveredByWalls(seen));
        _clearMask.Add(_doors.CellsCoveredByDoors(seen));
        _clearMask.Add(_roofs.CellsCoveredByRoofs(seen));
        _clearMask.Add(_basements.SoilAround);
        return _clearMask;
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
        _greyFog.Animate(_camera.Storey.Value < 0 ? GreyFogInBasement : 1f);
        _blackFog.Animate();
        _doors.Animate();
        _wallDecors.Animate();
        _pipes.Animate();
        _roofs.Animate(_camera.Storey.Value);
        _basements.Animate();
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