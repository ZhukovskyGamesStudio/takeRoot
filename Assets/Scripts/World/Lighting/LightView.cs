using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Переводит свет на полу в свет на экране. Целая стена нарисована поверх клеток за ней,
// поэтому освещена так, как пол перед ней, а не как комната, которую она закрывает
public class LightView {
    private const int PointsPerCell = LightMap.PointsPerCell;

    // Столько рядов точек рисуется за один шаг, и столько отправляется в видеокарту одним куском
    private const int RowsInStep = 4, UploadedRows = 64;

    // На сколько клеток вверх и вниз от точки пола видно её свет: им освещены стены перед ней и сбоку
    private const int ShownAbove = WallsView.FULL_WALL_HEIGHT + 3, ShownBelow = 2;

    // У боковой стены виден только верх, а лампа стоит ниже него
    private const float LampsOnSideWall = 0.25f;

    // Откуда боковая стена может быть освещена
    private static readonly Vector2Int[] WallSides = {
        Vector2Int.left, Vector2Int.right, new(-1, -1), new(1, -1), new(-1, 1), new(1, 1)
    };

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
    private readonly int[] _pointsBehindGlass;
    private readonly Dictionary<SpriteRenderer, List<int>>[] _pointsBehindGlow;

    // Какие клетки комнаты видно в окно. Лучей туда уходят сотни, а стены вокруг меняются редко
    private readonly Dictionary<WallDecor, (Vector2Int inside, List<int> points)> _roomsBehind = new();

    // Ряд, который считается сейчас: рисовать заново нужно, только если он отличается от прошлого
    private readonly int[] _rowPoints, _rowWalls;
    private readonly bool[] _rowSideWalls;

    // Что ещё не нарисовано на каждом этаже: ряды точек от x до y, y не входит
    private readonly Vector2Int[] _outdatedRows;

    // Ряды клеток, где поменялись стены или то, что их закрывает
    private readonly bool[] _isWallRowOutdated;

    // Площадка лестницы нарисована поверх комнаты за стеной, а освещена, как ступени под ней: здесь ряд клеток пола, чей свет на ней виден
    private readonly Dictionary<Vector2Int, int> _landings = new();

    private readonly StoreyBands _bands;
    private readonly RowsUploader<Color32> _daylightUploader, _lampsUploader;

    public LightView(LightMap map, LightingConfig config, RectInt cells, StoreyBands bands) {
        _bands = bands;
        _outdatedRows = new Vector2Int[bands.Count];
        _isWallRowOutdated = new bool[cells.height];
        _pointsBehindGlow = Enumerable.Range(0, bands.Count).Select(_ => new Dictionary<SpriteRenderer, List<int>>()).ToArray();
        _map = map;
        _config = config;
        _cells = cells;
        _shownPoints = new int[map.Width * map.Height];
        _pointsBehindGlass = new int[_shownPoints.Length];
        Array.Fill(_pointsBehindGlass, Dark);
        _rowPoints = new int[map.Width];
        _rowWalls = new int[map.Width];
        _rowSideWalls = new bool[map.Width];
        _isSideWall = new bool[_shownPoints.Length];
        _shownWalls = new int[_shownPoints.Length];
        _wallLamps = new Color[_shownPoints.Length];
        _daylightPixels = new Color32[_shownPoints.Length];
        _lampsPixels = new Color32[_shownPoints.Length];
        _daylightTexture = CreateTexture();
        _lampsTexture = CreateTexture();
        _daylightUploader = new RowsUploader<Color32>(_daylightTexture, UploadedRows);
        _lampsUploader = new RowsUploader<Color32>(_lampsTexture, UploadedRows);
        Transform root = new GameObject("Lighting").transform;
        _daylight = CreateLight("Daylight", _daylightTexture, root);
        _lamps = CreateLight("Lamps", _lampsTexture, root);
    }

    public void AddLanding(RectInt shown, int floor) {
        foreach (Vector2Int cell in shown.allPositionsWithin) {
            _landings[cell] = floor;
        }
    }

    public void SetDaylightColor(Color color) {
        _daylight.color = color;
    }

    public bool IsOutdated(int band) => _outdatedRows[band].x < _outdatedRows[band].y;

    // В этих клетках пола стало светлее или темнее
    public void Outdate(RectInt floor) {
        for (int band = 0; band < _bands.Count; band++) {
            RectInt area = _bands.GetArea(band);
            int bottom = Mathf.Max(area.yMin, floor.yMin - ShownBelow), top = Mathf.Min(area.yMax, floor.yMax + ShownAbove);
            if (bottom < top) {
                OutdateRows(band, (bottom - _cells.y) * PointsPerCell, (top - _cells.y) * PointsPerCell);
            }
        }
    }

    private void OutdateRows(int band, int first, int end) {
        Vector2Int rows = _outdatedRows[band];
        _outdatedRows[band] = IsOutdated(band) ? new Vector2Int(Mathf.Min(rows.x, first), Mathf.Max(rows.y, end)) : new Vector2Int(first, end);
    }

    // Поменялись стены, крыши или подвалы в рядах клеток от first до last
    public void OutdateWalls(int first, int last) {
        for (int y = Mathf.Max(first, _cells.yMin); y <= Mathf.Min(last, _cells.yMax - 1); y++) {
            _isWallRowOutdated[y - _cells.y] = true;
        }
    }

    // Рядом с этими клетками поменялись стены: из окон теперь видно другое
    public void ForgetRoomsNear(RectInt cells) {
        RectInt area = new(cells.position - Vector2Int.one * GlowDistance, cells.size + Vector2Int.one * (2 * GlowDistance));
        foreach (WallDecor window in _roomsBehind.Where(r => r.Key == null || area.Contains(r.Value.inside)).Select(r => r.Key).ToList()) {
            _roomsBehind.Remove(window);
        }
    }

    // Ряды, где картинка от этого поменяется, помечаются сами
    public IEnumerator SetWalls(int band, Func<Vector2Int, bool> isFullWall, IEnumerable<WallDecor> windows, IEnumerable<Rect> roofs, IEnumerable<Rect> buried) {
        RectInt area = _bands.GetArea(band);
        // Иначе лампы подвала, куда ещё не заглядывали, просвечивали бы сквозь землю
        List<(RectInt points, int shown)> covers = roofs.Select(r => (ToPoints(r), Sky)).Concat(buried.Select(b => (ToPoints(b), Dark))).ToList();
        HashSet<int> outdated = Enumerable.Range(area.yMin, area.height).Where(y => _isWallRowOutdated[y - _cells.y]).ToHashSet();
        Array.Clear(_isWallRowOutdated, area.yMin - _cells.y, area.height);
        foreach (int row in outdated.SelectMany(y => Enumerable.Range((y - _cells.y) * PointsPerCell, PointsPerCell))) {
            SetWalls(row, isFullWall);
            foreach ((RectInt points, int shown) in covers) {
                if (row >= points.yMin && row < points.yMax) {
                    int left = Mathf.Max(0, points.xMin), width = Mathf.Max(0, Mathf.Min(_map.Width, points.xMax) - left);
                    Array.Fill(_rowPoints, shown, left, width);
                    Array.Fill(_rowSideWalls, false, left, width);
                }
            }

            int start = row * _map.Width;
            if (!KeepRow(_rowPoints, _shownPoints, start) | !KeepRow(_rowWalls, _shownWalls, start) | !KeepRow(_rowSideWalls, _isSideWall, start)) {
                OutdateRows(band, row, row + 1);
            }

            yield return null;
        }

        foreach (WallDecor window in windows) {
            if (!window.GetWallCells().Any(c => outdated.Contains(c.y))) {
                continue;
            }

            AddGlass(window, isFullWall);
            if (window.Glow != null) {
                _pointsBehindGlow[band][window.Glow] = FindRoomBehind(window, isFullWall);
            }

            yield return null;
        }
    }

    // Возвращает, был ли ряд таким же
    private static bool KeepRow<T>(T[] row, T[] all, int start) where T : IEquatable<T> {
        Span<T> known = all.AsSpan(start, row.Length);
        bool isSame = known.SequenceEqual(row);
        row.CopyTo(known);
        return isSame;
    }

    private void SetWalls(int row, Func<Vector2Int, bool> isFullWall) {
        for (int x = 0; x < _cells.width; x++) {
            Vector2Int cell = _cells.min + new Vector2Int(x, row / PointsPerCell);
            if (_landings.TryGetValue(cell, out int floor)) {
                int start = x * PointsPerCell, floorRow = (floor + 1 - _cells.y) * PointsPerCell - 1;
                for (int column = start; column < start + PointsPerCell; column++) {
                    _rowPoints[column] = floorRow * _map.Width + column;
                }

                Array.Fill(_rowSideWalls, false, start, PointsPerCell);
                Array.Fill(_rowWalls, int.MaxValue, start, PointsPerCell);
                continue;
            }

            int wallY = GetCoveringWall(cell, isFullWall);
            bool isSideWall = wallY != int.MaxValue && !IsLitFloor(new Vector2Int(cell.x, wallY - 1));
            for (int column = x * PointsPerCell; column < (x + 1) * PointsPerCell; column++) {
                _rowPoints[column] = wallY == int.MaxValue ? row * _map.Width + column : GetPointNearWall(column, new Vector2Int(cell.x, wallY));
                _rowSideWalls[column] = isSideWall;
                _rowWalls[column] = isSideWall ? int.MaxValue : wallY;
            }
        }
    }

    private RectInt ToPoints(Rect area) {
        Vector2Int min = new(ToPoint(area.xMin, _cells.x), ToPoint(area.yMin, _cells.y));
        return new RectInt(min, new Vector2Int(ToPoint(area.xMax, _cells.x), ToPoint(area.yMax, _cells.y)) - min);
    }

    // На экране всё новое появляется разом, в последнем шаге
    public IEnumerator Draw(int band, float dayBrightness, IReadOnlyList<LightSource> sources) {
        Vector2Int rows = _outdatedRows[band];
        _outdatedRows[band] = default;
        if (rows.x < rows.y) {
            Array.Clear(_wallLamps, rows.x * _map.Width, (rows.y - rows.x) * _map.Width);
            RectInt area = _bands.GetArea(band);
            foreach (LightSource source in sources) {
                if (source.Wall != null && area.Contains(Vector2Int.RoundToInt(source.Origin))) {
                    LightWall(source, rows);
                }
            }

            yield return null;
            float lampFade = dayBrightness * _config.LampFadeInDaylight;
            for (int row = rows.x; row < rows.y; row++) {
                DrawRow(row, lampFade);
                if (row % RowsInStep == 0) {
                    yield return null;
                }
            }

            _daylightUploader.Upload(_daylightPixels, rows.x, rows.y - rows.x);
            _lampsUploader.Upload(_lampsPixels, rows.x, rows.y - rows.x);
        }

        DrawGlowingWindows(_pointsBehindGlow[band], dayBrightness);
    }

    // Стена освещена полом перед ней, поэтому без этого вокруг горящего светильника было бы темнее, чем внизу
    private void LightWall(LightSource source, Vector2Int rows) {
        if (source.Wall is not { } wall) {
            return;
        }

        int reach = Mathf.CeilToInt(source.Radius);
        for (int x = Mathf.Max(_cells.xMin, wall.x - reach); x <= Mathf.Min(_cells.xMax - 1, wall.x + reach); x++) {
            if (!_map.IsLit(source.Origin, new Vector2(x, source.Origin.y))) {
                continue;
            }

            for (int row = Mathf.Max(rows.x, (wall.y - _cells.y) * PointsPerCell); row < Mathf.Min(rows.y, (wall.y + WallsView.FULL_WALL_HEIGHT + 1 - _cells.y) * PointsPerCell); row++) {
                for (int dx = 0; dx < PointsPerCell; dx++) {
                    int point = row * _map.Width + (x - _cells.x) * PointsPerCell + dx;
                    if (_shownWalls[point] == wall.y) {
                        _wallLamps[point] += _map.GetLightOnWall(source, point);
                    }
                }
            }
        }
    }

    private void DrawRow(int row, float lampFade) {
        for (int i = row * _map.Width; i < (row + 1) * _map.Width; i++) {
            int shown = _shownPoints[i];
            float daylight = shown == Sky ? 1f : shown < 0 ? 0f : _map.Daylight[shown];
            Color lamps = shown < 0 ? Color.clear : Brightest(_map.Lamps[shown], _wallLamps[i]);
            int behind = _pointsBehindGlass[i];
            if (behind >= 0) {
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
        foreach (Vector2Int side in WallSides) {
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
            if (glow == null) {
                continue;
            }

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
        if (_roomsBehind.TryGetValue(window, out (Vector2Int inside, List<int> points) known) && known.inside == inside) {
            return known.points;
        }

        for (int x = -GlowDistance; x <= GlowDistance; x++) {
            for (int y = 0; y <= GlowDistance; y++) {
                Vector2Int cell = inside + new Vector2Int(x, y);
                if (IsFloor(cell) && _map.IsLit(inside, cell)) {
                    points.Add((cell.y - _cells.y) * PointsPerCell * _map.Width + (cell.x - _cells.x) * PointsPerCell);
                }
            }
        }

        _roomsBehind[window] = (inside, points);
        return points;
    }

    private void AddGlass(WallDecor window, Func<Vector2Int, bool> isFullWall) {
        Bounds bounds = window.GetComponentInChildren<SpriteRenderer>().bounds;
        foreach (Vector2Int wall in window.GetWallCells()) {
            bool isTransparent = isFullWall(wall) && IsFloor(wall + Vector2Int.up);
            int behindRow = (wall.y + 1 - _cells.y) * PointsPerCell;
            int bottom = ToPoint(bounds.min.y, _cells.y), top = ToPoint(bounds.max.y, _cells.y);
            for (int dx = 0; dx < PointsPerCell; dx++) {
                int column = (wall.x - _cells.x) * PointsPerCell + dx;
                for (int row = bottom; row < top; row++) {
                    bool isFloor = IsFloor(new Vector2Int(wall.x, _cells.y + row / PointsPerCell));
                    _pointsBehindGlass[row * _map.Width + column] = isTransparent ? (isFloor ? row : behindRow) * _map.Width + column : Dark;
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
