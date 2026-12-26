using System;
using System.Collections.Generic;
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

    // Для каждой точки экрана точка пола, чей свет на ней виден, или -1
    private readonly int[] _shownPoints;
    private readonly bool[] _isSideWall;

    // Стекло светится от того, что за ним
    private readonly Dictionary<int, int> _pointsBehindGlass = new();

    public LightView(LightMap map, LightingConfig config, RectInt cells) {
        _map = map;
        _config = config;
        _cells = cells;
        _shownPoints = new int[map.Width * map.Height];
        _isSideWall = new bool[_shownPoints.Length];
        _daylightPixels = new Color32[_shownPoints.Length];
        _lampsPixels = new Color32[_shownPoints.Length];
        _daylightTexture = CreateTexture();
        _lampsTexture = CreateTexture();
        Transform root = new GameObject("Lighting").transform;
        _daylight = CreateLight("Daylight", _daylightTexture, root);
        _lamps = CreateLight("Lamps", _lampsTexture, root);
    }

    public void SetDaylightColor(Color color) {
        _daylight.color = color;
    }

    public void SetWalls(Func<Vector2Int, bool> isFullWall, IEnumerable<WallDecor> windows) {
        for (int x = 0; x < _cells.width; x++) {
            for (int y = 0; y < _cells.height; y++) {
                Vector2Int cell = _cells.min + new Vector2Int(x, y);
                int wallY = GetCoveringWall(cell, isFullWall);
                bool isSideWall = wallY != int.MaxValue && !IsFloor(new Vector2Int(cell.x, wallY - 1));
                for (int dx = 0; dx < PointsPerCell; dx++) {
                    int column = x * PointsPerCell + dx;
                    int wallPoint = wallY == int.MaxValue ? -1 : GetPointNearWall(column, new Vector2Int(cell.x, wallY));
                    for (int dy = 0; dy < PointsPerCell; dy++) {
                        int point = (y * PointsPerCell + dy) * _map.Width + column;
                        _shownPoints[point] = wallY == int.MaxValue ? point : wallPoint;
                        _isSideWall[point] = isSideWall;
                    }
                }
            }
        }

        _pointsBehindGlass.Clear();
        foreach (WallDecor window in windows) {
            AddGlass(window, isFullWall);
        }
    }

    public void Draw(float dayBrightness) {
        for (int i = 0; i < _shownPoints.Length; i++) {
            int shown = _shownPoints[i];
            float daylight = shown < 0 ? 0f : _map.Daylight[shown];
            Color lamps = shown < 0 ? Color.clear : _map.Lamps[shown];
            if (_pointsBehindGlass.TryGetValue(i, out int behind)) {
                daylight = Mathf.Max(daylight, _map.Daylight[behind]);
                Color lampsBehind = _map.Lamps[behind];
                lamps = lampsBehind.maxColorComponent > lamps.maxColorComponent ? lampsBehind : lamps;
            }

            byte value = (byte)(daylight * byte.MaxValue);
            _daylightPixels[i] = new Color32(value, value, value, byte.MaxValue);
            lamps *= (1f - daylight * dayBrightness * _config.LampFadeInDaylight) * (_isSideWall[i] ? LampsOnSideWall : 1f);
            lamps.a = 1f;
            _lampsPixels[i] = lamps;
        }

        Upload(_daylightTexture, _daylightPixels);
        Upload(_lampsTexture, _lampsPixels);
    }

    public void Dispose() {
        if (_daylight != null) {
            Object.Destroy(_daylight.transform.parent.gameObject);
        }

        Object.Destroy(_daylightTexture);
        Object.Destroy(_lampsTexture);
    }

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
        if (IsFloor(wall + Vector2Int.down)) {
            return (row - 1) * _map.Width + column;
        }

        int left = (wall.x - _cells.x) * PointsPerCell - 1, right = left + PointsPerCell + 1;
        int best = -1;
        foreach (Vector2Int side in new[] {
                     Vector2Int.left, Vector2Int.right, new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1)
                 }) {
            if (!IsFloor(wall + side)) {
                continue;
            }

            int point = (row + side.y * PointsPerCell) * _map.Width + (side.x < 0 ? left : right);
            if (best < 0 || _map.Daylight[point] > _map.Daylight[best]) {
                best = point;
            }
        }

        return best;
    }

    private void AddGlass(WallDecor window, Func<Vector2Int, bool> isFullWall) {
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
                    _pointsBehindGlass[row * _map.Width + column] = behindRow * _map.Width + column;
                }
            }
        }
    }

    private bool IsFloor(Vector2Int cell) => _cells.Contains(cell) && !_map.IsWall(cell);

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

    private static void Upload(Texture2D texture, Color32[] pixels) {
        texture.SetPixelData(pixels, 0);
        texture.Apply(false);
    }
}
