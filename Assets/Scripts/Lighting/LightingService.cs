using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

// На улице светло, в дом свет попадает через окна и открытые проёмы, приборы светят сами.
// Только картинка: каждый игрок считает свет у себя, на игру он не влияет
public class LightingService : ILightingService, IUpdatable {
    private const float DayBrightnessStep = 0.05f;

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
    private HashSet<Vector2Int> _walls = new();
    private int _windowsVersion;
    private WallDecor[] _windows = Array.Empty<WallDecor>();
    private bool _areObstaclesOutdated = true, _areWallsOutdated = true, _isPictureOutdated = true;
    private readonly ReactiveProperty<float> _dayBrightness = new(1f);
    private float _shownDayBrightness;
    private SkyLook _sky = SkyLook.Ordinary;

    public IReadOnlyReactiveProperty<float> SkyBrightness => _dayBrightness;

    public LightingService(IConfigsProvider configsProvider, IUpdateService updateService, IGridService grid, IFogOfWarService fogOfWar,
        IIngameTimeService ingameTime, ICameraMovementService camera, InGameDaynightLightView globalLight) {
        _updateService = updateService;
        _grid = grid;
        _fogOfWar = fogOfWar;
        _timeConfig = configsProvider.IngameTimeConfig;
        _config = configsProvider.LightingConfig;
        _globalLight = globalLight;
        _cells = configsProvider.FogOfWarConfig.MapRect;
        _map = new LightMap(_config, _cells);
        _view = new LightView(_map, _config, _cells);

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
        if (_areObstaclesOutdated) {
            _areObstaclesOutdated = false;
            UpdateWalls();
        }

        if (AreSourcesChanged()) {
            _shownSources.Clear();
            _shownSources.AddRange(ActiveObjects<LightSource>.All.Select(s => (s, s.Origin)));
            _map.SpreadLamps(ActiveObjects<LightSource>.All);
            _isPictureOutdated = true;
        }

        if (_areWallsOutdated) {
            _areWallsOutdated = false;
            _view.SetWalls(_fogOfWar.IsWallFull, _windows, _fogOfWar.OpaqueRoofs, _fogOfWar.ClosedBasements);
            _isPictureOutdated = true;
        }

        if (_isPictureOutdated || Mathf.Abs(_dayBrightness.Value - _shownDayBrightness) > DayBrightnessStep) {
            _isPictureOutdated = false;
            _shownDayBrightness = _dayBrightness.Value;
            _view.Draw(_shownDayBrightness, ActiveObjects<LightSource>.All);
        }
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
        _areWallsOutdated = true;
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
    private void UpdateWalls() {
        HashSet<Vector2Int> walls = new(_grid.Walls);
        foreach (GridObject obstacle in _grid.Obstacles.Where(o => o.BlocksView)) {
            for (int x = 0; x < obstacle.SizeX; x++) {
                walls.Add(new Vector2Int(obstacle.X + x, obstacle.Y));
            }
        }

        if (walls.SetEquals(_walls) && WallDecor.WindowsVersion == _windowsVersion) {
            return;
        }

        _windowsVersion = WallDecor.WindowsVersion;

        _walls = walls;
        _windows = Object.FindObjectsByType<WallDecor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(d => d.IsWindow).ToArray();
        IEnumerable<Vector2Int> sideWindows = Object.FindObjectsByType<SideWindow>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).SelectMany(w => w.Cells);
        _map.SetCells(walls, _windows.SelectMany(w => w.GetWallCells()).Concat(sideWindows).ToHashSet(), FindFloor());
        _shownSources.Clear();
        _areWallsOutdated = true;
    }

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
            if (sources[i] != _shownSources[i].source || sources[i].Origin != _shownSources[i].origin) {
                return true;
            }
        }

        return false;
    }
}
