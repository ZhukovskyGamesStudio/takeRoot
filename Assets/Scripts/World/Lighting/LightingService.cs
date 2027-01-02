using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

// На улице светло, в дом свет попадает через окна и открытые проёмы, приборы светят сами.
// Только картинка: каждый игрок считает свет у себя, на игру он не влияет
public class LightingService : ILightingService, IUpdatable {
    private const float DayBrightnessStep = 0.05f, HiddenBandInterval = 0.1f;

    // Свет пересчитывается за несколько кадров: столько миллисекунд каждого он может занять
    private const float FrameBudget = 3f;

    private static readonly int DaylightColor = Shader.PropertyToID("_DaylightColor");

    private readonly IUpdateService _updateService;
    private readonly IGridService _grid;
    private readonly IFogOfWarService _fogOfWar;
    private readonly IngameTimeConfig _timeConfig;
    private readonly LightingConfig _config;
    private readonly InGameDaynightLightView _globalLight;
    private readonly LightMap _map;
    private readonly LightView _view;
    private readonly IDisposable _timeSubscription;

    private readonly List<(LightSource source, Vector2 origin)> _shownSources = new();
    private readonly RectInt _cells;
    private readonly OpaqueCells _opaqueCells;
    private readonly SlicedWork _work = new();
    private int _windowsVersion;

    // Крыши и земля над подвалами, которые закрывают свет сейчас
    private HashSet<Rect> _covers = new();
    private HashSet<Vector2Int> _windowCells = new(), _sideWindowCells;
    private ILookup<int, WallDecor> _windowsByBand = Array.Empty<WallDecor>().ToLookup(_ => 0);
    private bool _areObstaclesOutdated = true, _isStarted;

    // Этажи перерисовываются по одному за кадр, первым тот, на который смотрят
    private readonly StoreyBands _bands;
    private readonly bool[] _areWallsOutdated;
    private float _nextHiddenBand;
    private readonly IReadOnlyReactiveProperty<int> _shownStorey;
    private readonly ReactiveProperty<float> _dayBrightness = new(1f);
    private float _shownDayBrightness;
    private SkyLook _sky = SkyLook.Ordinary;

    public IReadOnlyReactiveProperty<float> SkyBrightness => _dayBrightness;

    public LightingService(LightingConfig config, IngameTimeConfig timeConfig, RectInt map, IUpdateService updateService, IGridService grid, IFogOfWarService fogOfWar,
        IIngameTimeService ingameTime, ICameraMovementService camera, InGameDaynightLightView globalLight) {
        _updateService = updateService;
        _grid = grid;
        _fogOfWar = fogOfWar;
        _timeConfig = timeConfig;
        _config = config;
        _globalLight = globalLight;
        _cells = map;
        _map = new LightMap(_config, _cells);
        _bands = new StoreyBands(_cells);
        _areWallsOutdated = new bool[_bands.Count];
        _opaqueCells = new OpaqueCells(grid);
        _shownStorey = camera.Storey;
        _view = new LightView(_map, _config, _cells, _bands);

        _grid.OnObstaclesChanged += OnObstaclesChanged;
        _fogOfWar.OnWallsChanged += OnWallsChanged;
        _timeSubscription = ingameTime.IngameTimeData.TimeOfDayInSeconds
            .CombineLatest(camera.Storey, (seconds, storey) => (seconds, isUnderground: storey < 0))
            .Subscribe(t => SetTimeOfDay(t.seconds, t.isUnderground));
        _updateService.Register(this);
    }

    public float GetDaylight(Vector2Int cell) => _map.GetDaylight(cell);

    public float GetLampLight(Vector2Int cell) => _map.GetLampLight(cell);

    public void SetSky(SkyLook look) {
        _sky = look;
    }

    public void Update() {
        if (!_isStarted) {
            _isStarted = true;
            _work.Start(DrawAll());
            _work.Finish();
            return;
        }

        if (!_work.IsBusy && FindWork() is { } work) {
            _work.Start(work);
        }

        _work.Run(FrameBudget);
    }

    // Начатое всегда доводится до конца, поэтому следующая работа видит уже готовый свет
    private IEnumerator FindWork() {
        if (_areObstaclesOutdated || WallDecor.WindowsVersion != _windowsVersion) {
            return UpdateWalls();
        }

        if (AreSourcesChanged()) {
            return UpdateLamps();
        }

        if (Mathf.Abs(_dayBrightness.Value - _shownDayBrightness) > DayBrightnessStep) {
            _shownDayBrightness = _dayBrightness.Value;
            _view.Outdate(_cells);
        }

        int shown = _bands.GetBand(_shownStorey.Value);
        if (IsOutdated(shown)) {
            return DrawBand(shown);
        }

        if (Time.unscaledTime < _nextHiddenBand) {
            return null;
        }

        _nextHiddenBand = Time.unscaledTime + HiddenBandInterval;
        for (int band = 0; band < _bands.Count; band++) {
            if (IsOutdated(band)) {
                return DrawBand(band);
            }
        }

        return null;
    }

    private bool IsOutdated(int band) => _areWallsOutdated[band] || _view.IsOutdated(band);

    private IEnumerator DrawAll() {
        _areObstaclesOutdated = false;
        _opaqueCells.FindChanged();
        _sideWindowCells = Object.FindObjectsByType<SideWindow>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).SelectMany(w => w.Cells).ToHashSet();
        foreach (Stairs stairs in Object.FindObjectsByType<Stairs>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            _view.AddLanding(stairs.Landing, stairs.Landing.yMin - 1);
        }

        FindWindows();
        _map.Init(_opaqueCells, _windowCells, FindFloor());
        yield return UpdateLamps(true);
        _shownDayBrightness = _dayBrightness.Value;
        _view.Outdate(_cells);
        _covers = _fogOfWar.OpaqueRoofs.Concat(_fogOfWar.ClosedBasements).ToHashSet();
        OutdateWalls(_cells.yMin, _cells.yMax);
        for (int band = 0; band < _bands.Count; band++) {
            yield return DrawBand(band);
        }
    }

    private IEnumerator DrawBand(int band) {
        if (_areWallsOutdated[band]) {
            _areWallsOutdated[band] = false;
            yield return _view.SetWalls(band, _fogOfWar.IsWallFull, _windowsByBand[band].Where(w => w != null), _fogOfWar.OpaqueRoofs, _fogOfWar.ClosedBasements);
        }

        yield return _view.Draw(band, _shownDayBrightness, ActiveObjects<LightSource>.All);
    }

    public void Dispose() {
        _timeSubscription.Dispose();
        _grid.OnObstaclesChanged -= OnObstaclesChanged;
        _fogOfWar.OnWallsChanged -= OnWallsChanged;
        _updateService.Unregister(this);
        _view.Dispose();
    }

    private void OnObstaclesChanged() {
        _areObstaclesOutdated = true;
    }

    private void OnWallsChanged() {
        foreach (int row in _fogOfWar.ChangedWallRows) {
            OutdateWalls(row, row + WallsView.FULL_WALL_HEIGHT);
        }

        HashSet<Rect> covers = _fogOfWar.OpaqueRoofs.Concat(_fogOfWar.ClosedBasements).ToHashSet();
        foreach (Rect cover in covers.Except(_covers).Concat(_covers.Except(covers))) {
            OutdateWalls(Mathf.FloorToInt(cover.yMin), Mathf.CeilToInt(cover.yMax));
        }

        _covers = covers;
    }

    private void OutdateWalls(int first, int last) {
        _view.OutdateWalls(first, last);
        for (int band = 0; band < _bands.Count; band++) {
            RectInt area = _bands.GetArea(band);
            _areWallsOutdated[band] |= first < area.yMax && last >= area.yMin;
        }
    }

    // Пока смотрят в подвал, время суток ничего не меняет
    private void SetTimeOfDay(float seconds, bool isUnderground) {
        Color sky = _sky.Paint(_timeConfig.DaynightLightColorGradient.Evaluate(_sky.GetPartOfDay(seconds / (_timeConfig.IngameDayInMinutes * 60), _timeConfig)));
        Color darkest = _config.Darkest, indoor = sky * _config.IndoorShare;
        indoor = new Color(Mathf.Max(indoor.r, darkest.r), Mathf.Max(indoor.g, darkest.g), Mathf.Max(indoor.b, darkest.b));
        sky = new Color(Mathf.Max(sky.r, indoor.r), Mathf.Max(sky.g, indoor.g), Mathf.Max(sky.b, indoor.b));
        _dayBrightness.Value = sky.maxColorComponent;
        if (isUnderground) {
            sky = indoor = _config.Basement;
        }

        _globalLight.SetColor(indoor);
        _globalLight.SetSkyColor(sky);
        Color outdoor = sky - indoor;
        // Прозрачность для источника света тоже множитель яркости
        outdoor.a = 1f;
        _view.SetDaylightColor(outdoor);
        Shader.SetGlobalColor(DaylightColor, sky);
    }

    // Мебель свет не закрывает, поэтому пересчёт нужен, только когда изменились стены или двери
    private IEnumerator UpdateWalls() {
        _areObstaclesOutdated = false;
        List<Vector2Int> changed = _opaqueCells.FindChanged();
        if (WallDecor.WindowsVersion != _windowsVersion) {
            HashSet<Vector2Int> old = _windowCells;
            FindWindows();
            changed.AddRange(old.Except(_windowCells).Concat(_windowCells.Except(old)));
            OutdateWalls(_cells.yMin, _cells.yMax);
        }

        if (changed.Count == 0) {
            yield break;
        }

        List<RectInt> lit = new();
        yield return _map.UpdateCells(changed, _opaqueCells, _windowCells, lit);
        foreach (RectInt area in lit) {
            _view.Outdate(area);
            _view.ForgetRoomsNear(area);
            OutdateWalls(area.yMin - 1, area.yMax + WallsView.FULL_WALL_HEIGHT);
        }

        // Пятна ламп рядом тоже другие
        _shownSources.Clear();
    }

    private void FindWindows() {
        _windowsVersion = WallDecor.WindowsVersion;
        IReadOnlyList<WallDecor> windows = ActiveObjects<WallDecor>.All;
        _windowCells = windows.SelectMany(w => w.GetWallCells()).Concat(_sideWindowCells).ToHashSet();
        _windowsByBand = windows.ToLookup(w => _bands.GetBand(w.transform.position.y));
    }

    private IEnumerator UpdateLamps(bool isAtOnce = false) {
        List<(LightSource source, Vector2 origin)> sources = ActiveObjects<LightSource>.All.Select(s => (s, s.Origin)).ToList();
        List<RectInt> lit = new();
        yield return _map.UpdateLamps(sources, lit, isAtOnce);
        foreach (RectInt area in lit) {
            _view.Outdate(area);
        }

        _shownSources.Clear();
        _shownSources.AddRange(sources);
    }

    // Полы за игру не меняются
    private HashSet<Vector2Int> FindFloor() {
        HashSet<Vector2Int> floor = new();
        foreach (TilemapTypeData data in Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                     .Where(t => t.Type == TilemapType.Floor)) {
            Tilemap tilemap = data.Tilemap != null ? data.Tilemap : data.GetComponent<Tilemap>();
            foreach ((Vector3Int position, TileBase _) in tilemap.GetExistingTiles()) {
                floor.Add(Vector2Int.RoundToInt(tilemap.GetCellCenterWorld(position)));
            }
        }

        return floor;
    }

    private bool AreSourcesChanged() {
        IReadOnlyList<LightSource> sources = ActiveObjects<LightSource>.All;
        if (sources.Count != _shownSources.Count) {
            return true;
        }

        for (int i = 0; i < sources.Count; i++) {
            if (!ReferenceEquals(sources[i], _shownSources[i].source) || sources[i].Origin != _shownSources[i].origin) {
                return true;
            }
        }

        return false;
    }
}
