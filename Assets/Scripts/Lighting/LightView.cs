using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Переводит свет на полу в свет на экране. Целая стена нарисована поверх клеток за ней,
// поэтому освещена так, как пол перед ней, а не как комната, которую она закрывает
public class LightView {
    private const int PointsPerCell = LightMap.PointsPerCell;

    // У боковой стены виден только верх, а лампа стоит ниже него
    private const float LampsOnSideWall = 0.25f;

    private readonly LightMap _map;
    private readonly LightingConfig _config;
    private readonly RectInt _cells;
    private readonly Light2D _daylight, _lamps;
    private readonly Texture2D _daylightTexture, _lampsTexture;
    private readonly Color32[] _daylightPixels, _lampsPixels;

    // Для каждой точки экрана точка пола, чей свет на ней виден, Sky или Dark
    private readonly int[] _shownPoints;
    private readonly bool[] _isSideWall;

    // Какая стена нарисована в точке экрана, и свет от светильников на ней
    private readonly int[] _shownWalls;
    private readonly Color[] _wallLamps;

    // Крыша освещена небом, а не комнатой под ней. Земля над подвалом не освещена ничем
    private const int Sky = -2, Dark = -1;

    // Свет лампы видно в каждое окно комнаты, даже если она стоит в другом углу
    private const int GlowDistance = 11;

    // Сквозь стекло цвет лампы бледнее, а само стекло остаётся заметным
    private const float GlowPaleness = 0.05f, MaxGlow = 0.3f;

    // Стекло прозрачное: сквозь него видно освещённую клетку за стеной
    private readonly Dictionary<int, int>[] _pointsBehindGlass;
    private readonly Dictionary<SpriteRenderer, List<int>>[] _pointsBehindGlow;

    private readonly StoreyBands _bands;
    private readonly RowsUploader<Color32> _daylightUploader, _lampsUploader;

    public LightView(LightMap map, LightingConfig config, RectInt cells, StoreyBands bands) {
        _bands = bands;
        _pointsBehindGlass = Enumerable.Range(0, bands.Count).Select(_ => new Dictionary<int, int>()).ToArray();
        _pointsBehindGlow = Enumerable.Range(0, bands.Count).Select(_ => new Dictionary<SpriteRenderer, List<int>>()).ToArray();
        _map = map;
        _config = config;
        _cells = cells;
        _shownPoints = new int[map.Width * map.Height];
        _isSideWall = new bool[_shownPoints.Length];
        _shownWalls = new int[_shownPoints.Length];
        _wallLamps = new Color[_shownPoints.Length];
        _daylightPixels = new Color32[_shownPoints.Length];
        _lampsPixels = new Color32[_shownPoints.Length];
        _daylightTexture = CreateTexture();
        _lampsTexture = CreateTexture();
        _daylightUploader = new RowsUploader<Color32>(_daylightTexture, bands.MaxHeight * PointsPerCell);
        _lampsUploader = new RowsUploader<Color32>(_lampsTexture, bands.MaxHeight * PointsPerCell);
        Transform root = new GameObject("Lighting").transform;
        _daylight = CreateLight("Daylight", _daylightTexture, root);
        _lamps = CreateLight("Lamps", _lampsTexture, root);
    }

    public void SetDaylightColor(Color color) {
        _daylight.color = color;
    }

    public void SetWalls(int band, Func<Vector2Int, bool> isFullWall, IEnumerable<WallDecor> windows, IEnumerable<Rect> roofs, IEnumerable<Rect> buried) {
        RectInt area = _bands.GetArea(band);
        Parallel.For(0, _cells.width, x => {
            for (int y = area.yMin - _cells.yMin; y < area.yMax - _cells.yMin; y++) {
                Vector2Int cell = _cells.min + new Vector2Int(x, y);
                int wallY = GetCoveringWall(cell, isFullWall);
                bool isSideWall = wallY != int.MaxValue && !IsLitFloor(new Vector2Int(cell.x, wallY - 1));
                for (int dx = 0; dx < PointsPerCell; dx++) {
                    int column = x * PointsPerCell + dx;
                    int wallPoint = wallY == int.MaxValue ? Dark : GetPointNearWall(column, new Vector2Int(cell.x, wallY));
                    for (int dy = 0; dy < PointsPerCell; dy++) {
                        int point = (y * PointsPerCell + dy) * _map.Width + column;
                        _shownPoints[point] = wallY == int.MaxValue ? point : wallPoint;
                        _isSideWall[point] = isSideWall;
                        _shownWalls[point] = isSideWall ? int.MaxValue : wallY;
                    }
                }
            }
        });

        foreach (Rect roof in roofs) {
            Cover(roof, area, Sky);
        }

        // Иначе лампы подвала, куда ещё не заглядывали, просвечивали бы сквозь землю
        foreach (Rect basement in buried) {
            Cover(basement, area, Dark);
        }

        _pointsBehindGlass[band].Clear();
        _pointsBehindGlow[band].Clear();
        foreach (WallDecor window in windows) {
            AddGlass(window, isFullWall, _pointsBehindGlass[band]);
            if (window.Glow != null) {
                _pointsBehindGlow[band][window.Glow] = FindRoomBehind(window, isFullWall);
            }
        }
    }

    private void Cover(Rect area, RectInt band, int shown) {
        int bottom = (band.yMin - _cells.y) * PointsPerCell, top = (band.yMax - _cells.y) * PointsPerCell;
        for (int row = Mathf.Max(bottom, ToPoint(area.yMin, _cells.y)); row < Mathf.Min(top, ToPoint(area.yMax, _cells.y)); row++) {
            for (int column = Mathf.Max(0, ToPoint(area.xMin, _cells.x)); column < Mathf.Min(_map.Width, ToPoint(area.xMax, _cells.x)); column++) {
                _shownPoints[row * _map.Width + column] = shown;
                _isSideWall[row * _map.Width + column] = false;
            }
        }
    }

    public void Draw(int band, float dayBrightness, IReadOnlyList<LightSource> sources) {
        RectInt area = _bands.GetArea(band);
        int firstRow = (area.yMin - _cells.y) * PointsPerCell, rows = area.height * PointsPerCell;
        System.Array.Clear(_wallLamps, firstRow * _map.Width, rows * _map.Width);
        foreach (LightSource source in sources) {
            if (area.Contains(Vector2Int.RoundToInt(source.Origin))) {
                LightWall(source);
            }
        }

        float lampFade = dayBrightness * _config.LampFadeInDaylight;
        Dictionary<int, int> glass = _pointsBehindGlass[band];
        Parallel.For(firstRow, firstRow + rows, row => DrawRow(row, lampFade, glass));
        _daylightUploader.Upload(_daylightPixels, firstRow, rows);
        _lampsUploader.Upload(_lampsPixels, firstRow, rows);
        DrawGlowingWindows(_pointsBehindGlow[band], dayBrightness);
    }

    // Стена освещена полом перед ней, поэтому без этого вокруг горящего светильника было бы темнее, чем внизу
    private void LightWall(LightSource source) {
        if (source.Wall is not { } wall) {
            return;
        }

        int reach = Mathf.CeilToInt(source.Radius);
        for (int x = Mathf.Max(_cells.xMin, wall.x - reach); x <= Mathf.Min(_cells.xMax - 1, wall.x + reach); x++) {
            if (!_map.IsLit(source.Origin, new Vector2(x, source.Origin.y))) {
                continue;
            }

            for (int row = (wall.y - _cells.y) * PointsPerCell; row < Mathf.Min(_map.Height, (wall.y + WallsView.FULL_WALL_HEIGHT + 1 - _cells.y) * PointsPerCell); row++) {
                for (int dx = 0; dx < PointsPerCell; dx++) {
                    int point = row * _map.Width + (x - _cells.x) * PointsPerCell + dx;
                    if (_shownWalls[point] == wall.y) {
                        _wallLamps[point] += _map.GetLightOnWall(source, point);
                    }
                }
            }
        }
    }

    private void DrawRow(int row, float lampFade, Dictionary<int, int> glass) {
        for (int i = row * _map.Width; i < (row + 1) * _map.Width; i++) {
            int shown = _shownPoints[i];
            float daylight = shown == Sky ? 1f : shown < 0 ? 0f : _map.Daylight[shown];
            Color lamps = shown < 0 ? Color.clear : Brightest(_map.Lamps[shown], _wallLamps[i]);
            if (glass.TryGetValue(i, out int behind)) {
                daylight = Mathf.Max(daylight, _map.Daylight[behind]);
                Color lampsBehind = _map.Lamps[behind];
                lamps = lampsBehind.maxColorComponent > lamps.maxColorComponent ? lampsBehind : lamps;
            }

            byte value = (byte)(daylight * byte.MaxValue);
            _daylightPixels[i] = new Color32(value, value, value, byte.MaxValue);
            lamps *= (1f - daylight * lampFade) * (_isSideWall[i] ? LampsOnSideWall : 1f);
            lamps.a = 1f;
            _lampsPixels[i] = lamps;
        }
    }

    public void Dispose() {
        if (_daylight != null) {
            Object.Destroy(_daylight.transform.parent.gameObject);
        }

        _daylightUploader.Dispose();
        _lampsUploader.Dispose();
        Object.Destroy(_daylightTexture);
        Object.Destroy(_lampsTexture);
    }

    private static Color Brightest(Color a, Color b) => new(Mathf.Max(a.r, b.r), Mathf.Max(a.g, b.g), Mathf.Max(a.b, b.b));

    // Ближняя к камере стена, нарисованная поверх клетки. Срезанная стена видна только на своей
    private int GetCoveringWall(Vector2Int cell, Func<Vector2Int, bool> isFullWall) {
        for (int y = cell.y - WallsView.FULL_WALL_HEIGHT; y <= cell.y; y++) {
            if (isFullWall(new Vector2Int(cell.x, y))) {
                return y;
            }
        }

        return _map.IsWall(cell) ? cell.y : int.MaxValue;
    }

    // Стену освещает пол перед ней, а боковую, у которой спереди снова стена, более светлая из сторон
    private int GetPointNearWall(int column, Vector2Int wall) {
        int row = (wall.y - _cells.y) * PointsPerCell;
        if (IsLitFloor(wall + Vector2Int.down)) {
            return (row - 1) * _map.Width + column;
        }

        int left = (wall.x - _cells.x) * PointsPerCell - 1, right = left + PointsPerCell + 1;
        int best = -1;
        foreach (Vector2Int side in new[] {
                     Vector2Int.left, Vector2Int.right, new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1)
                 }) {
            if (!IsLitFloor(wall + side)) {
                continue;
            }

            int point = (row + side.y * PointsPerCell) * _map.Width + (side.x < 0 ? left : right);
            if (best < 0 || _map.Daylight[point] > _map.Daylight[best]) {
                best = point;
            }
        }

        return best;
    }

    private void DrawGlowingWindows(Dictionary<SpriteRenderer, List<int>> pointsBehindGlow, float dayBrightness) {
        float darkness = Mathf.InverseLerp(_config.WindowGlowSky.y, _config.WindowGlowSky.x, dayBrightness);
        foreach ((SpriteRenderer glow, List<int> points) in pointsBehindGlow) {
            Color brightest = Color.clear;
            foreach (int point in points) {
                Color lamps = _map.Lamps[point];
                brightest = lamps.maxColorComponent > brightest.maxColorComponent ? lamps : brightest;
            }

            float strength = Mathf.Clamp01(brightest.maxColorComponent * _config.WindowGlow) * MaxGlow * darkness;
            glow.enabled = strength > 0.01f;
            if (glow.enabled) {
                Color color = Color.Lerp(brightest / brightest.maxColorComponent, Color.white, GlowPaleness);
                color.a = strength;
                glow.color = color;
            }
        }
    }

    // У срезанной стены комнату видно и так, и окно не светится
    private List<int> FindRoomBehind(WallDecor window, Func<Vector2Int, bool> isFullWall) {
        List<int> points = new();
        Vector2Int[] walls = window.GetWallCells().Where(isFullWall).ToArray();
        if (walls.Length == 0) {
            return points;
        }

        Vector2Int inside = walls[walls.Length / 2] + Vector2Int.up;
        for (int x = -GlowDistance; x <= GlowDistance; x++) {
            for (int y = 0; y <= GlowDistance; y++) {
                Vector2Int cell = inside + new Vector2Int(x, y);
                if (IsFloor(cell) && _map.IsLit(inside, cell)) {
                    points.Add((cell.y - _cells.y) * PointsPerCell * _map.Width + (cell.x - _cells.x) * PointsPerCell);
                }
            }
        }

        return points;
    }

    private void AddGlass(WallDecor window, Func<Vector2Int, bool> isFullWall, Dictionary<int, int> glass) {
        Bounds bounds = window.GetComponentInChildren<SpriteRenderer>().bounds;
        foreach (Vector2Int wall in window.GetWallCells()) {
            if (!isFullWall(wall) || !IsFloor(wall + Vector2Int.up)) {
                continue;
            }

            int behindRow = (wall.y + 1 - _cells.y) * PointsPerCell;
            int bottom = ToPoint(bounds.min.y, _cells.y), top = ToPoint(bounds.max.y, _cells.y);
            for (int dx = 0; dx < PointsPerCell; dx++) {
                int column = (wall.x - _cells.x) * PointsPerCell + dx;
                for (int row = bottom; row < top; row++) {
                    bool isFloor = IsFloor(new Vector2Int(wall.x, _cells.y + row / PointsPerCell));
                    glass[row * _map.Width + column] = (isFloor ? row : behindRow) * _map.Width + column;
                }
            }
        }
    }

    private bool IsFloor(Vector2Int cell) => _cells.Contains(cell) && !_map.IsWall(cell);

    // Грунт за стеной подвала всегда тёмный, стену освещает комната
    private bool IsLitFloor(Vector2Int cell) => IsFloor(cell) && !_map.IsSoil(cell);

    private static int ToPoint(float position, int cellsMin) => Mathf.RoundToInt((position - cellsMin + 0.5f) * PointsPerCell);

    private Texture2D CreateTexture() {
        return new Texture2D(_map.Width, _map.Height, TextureFormat.RGBA32, false, true) {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    private Light2D CreateLight(string name, Texture2D texture, Transform parent) {
        Light2D light = new GameObject(name).AddComponent<Light2D>();
        light.transform.SetParent(parent, false);
        // Клетка с целыми координатами занимает по полклетки в каждую сторону от них
        light.transform.position = _cells.min - Vector2.one / 2f + (Vector2)_cells.size / 2f;
        light.lightType = Light2D.LightType.Sprite;
        light.lightCookieSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one / 2f,
            PointsPerCell, 0, SpriteMeshType.FullRect);
        light.targetSortingLayers = new[] { SortingLayer.NameToID("Default") };
        light.intensity = 1f;
        light.color = Color.white;
        return light;
    }
}
