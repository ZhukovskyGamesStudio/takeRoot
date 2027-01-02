using System;
using System.Collections;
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

    // Туман доезжает за несколько кадров: столько миллисекунд каждого он может занять
    private const float FrameBudget = 3f;

    // Столько рядов карты обрабатывается за один шаг
    private const int RowsInStep = 32;

    private const string SharedKey = "fog";
    private const float ShareInterval = 1f;

    private readonly IUpdateService _updateService;
    private readonly IInhabitantsService _inhabitants;
    private readonly IPlayerService _player;
    private readonly IGridService _grid;
    private readonly WallsView _walls;
    private readonly WallDecorsView _wallDecors;
    private readonly PipesFadingView _pipes;
    private readonly DoorsView _doors;
    private readonly RoofsView _roofs = new();
    private readonly BasementsView _basements = new();
    private readonly ICameraMovementService _camera;
    private readonly IInputService _input;
    private readonly OpaqueCells _opaqueCells;
    private readonly SlicedWork _work = new();
    private FogOfWarConfig _config;

    private readonly FogLayerView _blackFog, _greyFog;
    private readonly CellMask _visibleMask, _coveredMask, _clearMask, _climberMask;
    private readonly Dictionary<Race, CellMask> _openedMasks = new();

    // Разведанное глазами хоста, ещё не показанное
    private readonly List<CellMask.Row> _sharedRows = new();

    private float _cooldown;
    private readonly IDisposable _raceSubscription, _zoomSubscription;

    public FogOfWarService(FogOfWarConfig config, IUpdateService updateService, IInhabitantsService inhabitants,
        IPlayerService player, IGridService grid, ICameraMovementService camera, ISharingService sharing, IInputService input) {
        _input = input;
        _updateService = updateService;
        _inhabitants = inhabitants;
        _player = player;
        _grid = grid;
        _camera = camera;
        _config = config;
        var tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _blackFog = new FogLayerView(tilemaps.First(t => t.Type == TilemapType.FogOfWarBlack).Tilemap, _config.FogMaterial, _config.MapRect);
        _greyFog = new FogLayerView(tilemaps.First(t => t.Type == TilemapType.FogOfWarGrey).Tilemap, _config.FogMaterial, _config.MapRect);
        _visibleMask = new CellMask(_config.MapRect);
        _coveredMask = new CellMask(_config.MapRect);
        _clearMask = new CellMask(_config.MapRect);
        _climberMask = new CellMask(_config.MapRect);
        _opaqueCells = new OpaqueCells(_grid);
        _walls = new WallsView(_config.WallTiles, _config.MapRect, c => Storeys.IsUnderground(c.y) && !_grid.OnMap(new Vector3(c.x, c.y)));
        _doors = new DoorsView(_walls);
        _wallDecors = new WallDecorsView(_walls);
        _pipes = new PipesFadingView(_walls);
        _updateService.Register(this);

        foreach (Race race in new[] { Race.Robots, Race.Plants }) {
            _openedCellsD[race] = new HashSet<Vector2Int>();
            _openedMasks[race] = new CellMask(_config.MapRect);
        }

        sharing.ShareEach(SharedKey, GetPartnerRows, (w, r) => w.Write((ushort)r.Number), WriteRow, r => new CellMask.Row { Number = r.ReadUInt16() }, ReadRow, ShareInterval);
        _grid.OnObstaclesChanged += OnObstaclesChanged;
        _work.Start(UpdateVisibleCells());
        _work.Finish();
        _raceSubscription = _player.MyRace.Skip(1).Subscribe(_ => ShowFogOfCurrentPlayer());
        _zoomSubscription = _camera.IsFar.Skip(1).Subscribe(_ => RestartUpdate());
    }

    // Что видно с клетки, не меняется, пока стоят те же стены и двери, а ходят поселенцы по одним и тем же местам
    private readonly Dictionary<Vector2Int, HashSet<Vector2Int>> _viewsFrom = new();

    private bool _areObstaclesOutdated = true, _areDecorsOutdated = true;

    // Поменялись стены, двери или то, что на них висит
    private bool _isMapOutdated;

    private readonly Dictionary<Race, HashSet<Vector2Int>> _openedCellsD = new();

    // Пока не разведали нового, срез стен и чёрный туман остаются прежними, сколько бы поселенцы ни ходили
    private bool _isExploredOutdated = true, _isRedrawNeeded = true;

    private static readonly Vector2Int ClimberArea = new(5, 6);
    private HashSet<Vector2Int> _visibleCells = new();

    // Поднимающийся по лестнице нарисован поверх соседней комнаты: туман с этого места убираем, но комнату не открываем
    private HashSet<Vector2Int> _climberCells = new();

    private HashSet<Vector2Int> _openedCells => _openedCellsD[_player.MyRace.Value];

    // У каждой расы своя разведка, поэтому при смене игрока карта открывается заново
    private void ShowFogOfCurrentPlayer() {
        _visibleCells.Clear();
        RestartUpdate();
    }

    private void RestartUpdate() {
        _walls.OutdateAll();
        _isExploredOutdated = _isRedrawNeeded = true;
        _work.Start(UpdateVisibleCells());
    }

    public event Action OnWallsChanged;

    public bool IsWallFull(Vector2Int cell) => _walls.IsFull(cell);

    public IReadOnlyCollection<int> ChangedWallRows => _walls.ChangedRows;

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

    // Дверь выломали или поставили: виды меняются только рядом с ней
    private void FindChangedObstacles() {
        _areObstaclesOutdated = false;
        List<Vector2Int> changed = _opaqueCells.FindChanged();
        _doors.SetObstacles(_grid.ViewBlockers);
        if (changed.Count == 0) {
            return;
        }

        _isMapOutdated = true;
        int reach = _config.ViewRadius + 1;
        foreach (Vector2Int cell in _viewsFrom.Keys.Where(c => changed.Any(b => (b - c).sqrMagnitude <= reach * reach)).ToList()) {
            _viewsFrom.Remove(cell);
        }
    }

    // Видно всё, что видит хотя бы один свой поселенец
    private IEnumerator UpdateVisibleCells() {
        if (DevFlags.IsUnfogingDisabled) {
            yield break;
        }

        if (_areObstaclesOutdated) {
            FindChangedObstacles();
            yield return null;
        }

        _isMapOutdated |= _wallDecors.FindNew() || _areDecorsOutdated;
        _areDecorsOutdated = false;
        // Второй игрок продолжает разведку, пока смотрят за первого. Вдвоём хосту тоже нужно знать, что она открыла
        Race otherRace = _player.MyRace.Value.GetOther();
        HashSet<Vector2Int> seenByOther = new();
        yield return FindCellsVisibleTo(otherRace, seenByOther);
        foreach (Vector2Int cell in seenByOther.Where(_openedCellsD[otherRace].Add)) {
            _openedMasks[otherRace].Set(cell, true);
        }

        OpenSharedCells();

        HashSet<Vector2Int> visible = new();
        yield return FindCellsVisibleTo(_player.MyRace.Value, visible);
        HashSet<Vector2Int> climbers = GetCellsOfClimbers();
        if (!_isRedrawNeeded && !_isMapOutdated && visible.SetEquals(_visibleCells) && climbers.SetEquals(_climberCells)) {
            yield break;
        }

        // До конца перерисовки, даже если её прервут
        _isRedrawNeeded = true;
        _visibleCells = visible;
        _climberCells = climbers;
        foreach (Vector2Int cell in visible.Where(_openedCells.Add)) {
            _openedMasks[_player.MyRace.Value].Set(cell, true);
            _walls.OutdateNear(cell);
            _isExploredOutdated = true;
        }

        yield return null;
        yield return Redraw();
    }

    // Поселенцы у второго игрока ходят не совсем так же, и без хоста разведанное понемногу разошлось бы
    private IEnumerable<CellMask.Row> GetPartnerRows() => _openedMasks[_player.MyRace.Value.GetOther()].UsedRows;

    private static void WriteRow(SharedWriter writer, CellMask.Row row) {
        writer.Write(row.Cells.Length);
        writer.Write(row.Cells);
    }

    private void ReadRow(SharedReader reader, CellMask.Row row) {
        row.Cells = reader.ReadBytes(reader.ReadInt32());
        _sharedRows.Add(row);
    }

    // Не сразу при получении: перерисовка идёт несколько кадров и не заметила бы новых клеток
    private void OpenSharedCells() {
        CellMask opened = _openedMasks[_player.MyRace.Value];
        foreach (Vector2Int cell in _sharedRows.SelectMany(opened.GetCells).Where(_openedCells.Add)) {
            opened.Set(cell, true);
            _walls.OutdateNear(cell);
            _isExploredOutdated = _isRedrawNeeded = true;
        }

        _sharedRows.Clear();
    }

    private IEnumerator FindCellsVisibleTo(Race race, HashSet<Vector2Int> visible) {
        // Места запоминаем сразу: за несколько кадров кто-нибудь может погибнуть
        foreach (Vector2Int cell in _inhabitants.GetInhabitants(race).Select(s => s.PosOnGrid).ToList()) {
            visible.UnionWith(GetCellsVisibleFrom(cell));
            yield return null;
        }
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
        foreach (IInhabitant settler in _inhabitants.GetInhabitants(_player.MyRace.Value)) {
            Vector2Int drawn = Vector2Int.RoundToInt(settler.Position);
            if ((drawn - settler.PosOnGrid).sqrMagnitude > 2) {
                cells.UnionWith(new RectInt(drawn - ClimberArea / 2, ClimberArea).GetCells());
            }
        }

        return cells;
    }

    // Луч вдоль стены упирается в неё раньше дальних клеток, и туман ложился бы на стену рваными кусками
    private void AddWallsNearSeenFloor(HashSet<Vector2Int> visible) {
        foreach (Vector2Int cell in visible.Where(c => !_opaqueCells.Contains(c)).ToList()) {
            for (int x = -1; x <= 1; x++) {
                for (int y = -1; y <= 1; y++) {
                    Vector2Int neighbor = cell + new Vector2Int(x, y);
                    if (_opaqueCells.Contains(neighbor)) {
                        visible.Add(neighbor);
                    }
                }
            }
        }
    }

    // Всё заново и сразу: когда разведанное поменяли в обход поселенцев
    private void RedrawFog() {
        foreach ((Race race, CellMask opened) in _openedMasks) {
            opened.Clear();
            opened.Add(_openedCellsD[race]);
        }

        _walls.OutdateAll();
        _isExploredOutdated = _isRedrawNeeded = true;
        _work.Start(Redraw());
        _work.Finish();
    }

    // Сначала считается всё новое, и только потом разом показывается: иначе за срезанной стеной на миг открылось бы лишнее
    private IEnumerator Redraw() {
        bool isFar = _camera.IsFar.Value;
        CellMask opened = _openedMasks[_player.MyRace.Value];
        List<Vector2Int> settlers = _inhabitants.GetInhabitants(_player.MyRace.Value).Select(s => s.PosOnGrid).ToList();
        yield return _roofs.UpdateTransparency(opened, _opaqueCells, settlers, isFar);
        bool areRoofsChanged = _roofs.IsChanged;
        _isMapOutdated |= _basements.UpdateOpened(opened, _climberCells);
        // Чёрный туман зависит и от того, какие крыши и подвалы открыты
        bool isExploredOutdated = _isExploredOutdated || _isMapOutdated || areRoofsChanged || _climberCells.Count > 0 || !_climberMask.IsEmpty;
        // Издали улицу видно целиком: дома закрыты, а внутрь смотрят вблизи. Подвалы видны и издали
        yield return _walls.UpdateRows(opened, c => isFar && !Storeys.IsUnderground(c.y) && !_roofs.IsWallHidden(c));
        yield return _wallDecors.UpdateTransparency(settlers);
        yield return _pipes.UpdateTransparency(settlers);
        if (isExploredOutdated) {
            _doors.UpdateTransparency(opened, _opaqueCells, isFar);
            yield return null;
        }

        List<RectInt> foggedAreas = _roofs.OpenedUpperStoreys.Concat(_basements.Opened).ToList();
        _climberMask.Clear();
        _climberMask.Add(_climberCells);
        _visibleMask.Clear();
        _visibleMask.Add(_visibleCells);
        yield return FindClearCells(_visibleMask);
        yield return _greyFog.Prepare(_clearMask, _climberMask, foggedAreas);
        if (isExploredOutdated) {
            yield return FindClearCells(opened);
            yield return _blackFog.Prepare(_clearMask, _climberMask, foggedAreas);
        }

        _roofs.ShowTransparency(opened);
        bool areWallsChanged = _walls.DrawTiles() || areRoofsChanged || _isMapOutdated;
        _greyFog.Show();
        _blackFog.Show();
        _isExploredOutdated = _isRedrawNeeded = _isMapOutdated = false;
        if (areWallsChanged) {
            OnWallsChanged?.Invoke();
        }

        _walls.ChangedRows.Clear();
    }

    // Клетки, на которых тумана нет: видимые и те, поверх которых нарисованы стены, двери и крыши
    private IEnumerator FindClearCells(CellMask seen) {
        _coveredMask.Clear();
        _coveredMask.Add(_doors.CellsCoveredByDoors(seen));
        _roofs.AddCoveredCells(seen, _openedMasks[_player.MyRace.Value], _coveredMask);
        _coveredMask.Add(_basements.SoilAround);
        yield return null;
        for (int row = 0; row < _clearMask.Rows; row++) {
            _clearMask.CopyRow(seen, row);
            _clearMask.AddRow(row, _coveredMask, row);
            _walls.AddCoveredCells(seen, row, _clearMask);
            if (row % RowsInStep == 0) {
                yield return null;
            }
        }
    }

    private void AddCellsVisibleFrom(Vector2Int from, int radius, HashSet<Vector2Int> visible) {
        for (int i = -radius; i <= radius; i++) {
            for (int j = -radius; j <= radius; j++) {
                Vector2Int cell = new(from.x + i, from.y + j);
                if ((cell - from).sqrMagnitude <= radius * radius && LineOfViewAlgorithm.CanSee(from, cell, _opaqueCells.All)) {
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

                if (!LineOfViewAlgorithm.CanSee(tile, tileCoord, _opaqueCells.All)) {
                    continue;
                }

                _openedCells.Add(tileCoord);
            }
        }

        RedrawFog();
    }

    private Vector2Int? GetCellUnderCursor() => _camera.Storey.Value != 0 || _input.IsPointerOverUi() ? null : Vector2Int.RoundToInt(_input.GetWorldMousePosition());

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
        if (_roofs.PointAt(GetCellUnderCursor(), _openedMasks[_player.MyRace.Value])) {
            _isRedrawNeeded = true;
            _work.Start(UpdateVisibleCells());
        }

        _roofs.Animate(_camera.Storey.Value);
        _basements.Animate();
        _cooldown += Time.deltaTime;

        if (_cooldown >= _config.UpdateFogCooldown && !_work.IsBusy) {
            _cooldown = 0;
            _work.Start(UpdateVisibleCells());
        }

        _work.Run(FrameBudget);

        if (DevFlags.FogHControls) {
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