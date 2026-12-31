using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Tilemaps;

// Один слой тумана: маска в полклетки, по которой шейдер рисует цельное облако с пикселем обычного размера
public class FogLayerView {
    private const int TilesPerCell = FogOfWarService.TILES_PER_CELL;
    private const float FadeTime = 0.6f;
    private const int UploadedRows = 64;

    private static readonly int Mask = Shader.PropertyToID("_FogMask");
    private static readonly int PreviousMask = Shader.PropertyToID("_PreviousFogMask");
    private static readonly int MaskRect = Shader.PropertyToID("_FogMaskRect");
    private static readonly int Blend = Shader.PropertyToID("_FogBlend");
    private static readonly int FogTime = Shader.PropertyToID("_FogTime");

    private readonly Tilemap _tilemap;
    private readonly SpriteRenderer _renderer;
    private readonly Material _material;
    private readonly RectInt _tiles;
    private readonly byte[] _pixels, _shownPixels;

    private readonly Texture2D _mask, _previousMask;
    private readonly RowsUploader<byte> _maskUploader, _previousMaskUploader;

    // Что нарисовано сейчас. Карта со всеми этажами огромная, а за шаг поселенца меняется пара десятков строк
    private readonly CellMask _drawnCells, _drawnClimbers;
    private readonly bool[] _isRowOutdated, _isRowFading;
    private IReadOnlyList<RectInt> _drawnAreas;
    private float _fade = 1f;

    // Тайлмап остаётся владельцем слоя: от него берём порядок отрисовки и цвет, который меняет админка
    public FogLayerView(Tilemap tilemap, Material material, RectInt cells) {
        _tilemap = tilemap;
        _tiles = new RectInt(cells.position * TilesPerCell, cells.size * TilesPerCell);
        _pixels = new byte[_tiles.width * _tiles.height];
        _shownPixels = new byte[_pixels.Length];
        System.Array.Fill(_shownPixels, byte.MaxValue);
        System.Array.Fill(_pixels, byte.MaxValue);
        _mask = CreateMask();
        _previousMask = CreateMask();
        _maskUploader = new RowsUploader<byte>(_mask, UploadedRows);
        _previousMaskUploader = new RowsUploader<byte>(_previousMask, UploadedRows);
        _drawnCells = new CellMask(cells);
        _drawnClimbers = new CellMask(cells);
        _isRowOutdated = new bool[cells.height];
        _isRowFading = new bool[cells.height];
        _material = new Material(material);
        _material.SetTexture(Mask, _mask);
        _material.SetTexture(PreviousMask, _previousMask);

        tilemap.ClearAllTiles();
        TilemapRenderer tilemapRenderer = tilemap.GetComponent<TilemapRenderer>();
        tilemapRenderer.enabled = false;

        // Клетка с целыми координатами занимает по полклетки в каждую сторону от них
        Vector2 min = cells.min - Vector2.one / 2f;
        Vector2 size = cells.size;
        _renderer = new GameObject("FogView").AddComponent<SpriteRenderer>();
        _renderer.transform.SetParent(tilemap.transform.parent, false);
        _renderer.transform.position = min + size / 2f;
        _renderer.transform.localScale = new Vector3(size.x, size.y, 1f);
        _renderer.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2f, 1f, 0, SpriteMeshType.FullRect);
        _renderer.sharedMaterial = _material;
        _renderer.sortingLayerID = tilemapRenderer.sortingLayerID;
        _renderer.sortingOrder = tilemapRenderer.sortingOrder;
        _material.SetVector(MaskRect, new Vector4(min.x, min.y, size.x, size.y));

        CellMask nothing = new(cells);
        Draw(nothing, nothing, System.Array.Empty<RectInt>());
        _fade = 1f;
    }

    // Там, где лежат верхние этажи и подвалы, туман закрывает только foggedAreas в клетках: между домами видно улицу внизу или землю
    public void Draw(CellMask clearCells, CellMask climberCells, IReadOnlyList<RectInt> foggedAreas) {
        if (!FindOutdatedRows(clearCells, climberCells, foggedAreas)) {
            return;
        }

        Parallel.For(0, _isRowOutdated.Length, KeepShownFog);
        Upload(_previousMaskUploader, _shownPixels, _isRowFading);
        Parallel.For(0, _isRowOutdated.Length, row => DrawRow(row, clearCells, climberCells, foggedAreas));
        Upload(_maskUploader, _pixels, _isRowOutdated);
        // Дальше плавно меняются только эти строки, а у остальных прошлая маска совпадает с новой
        System.Array.Copy(_isRowOutdated, _isRowFading, _isRowFading.Length);
        _fade = 0f;
        // Сразу, а не в следующем кадре: иначе новая маска на кадр покажется целиком
        _material.SetFloat(Blend, _fade);
    }

    // Клетка видна или нет ещё и по соседям, поэтому вместе со строкой устарели соседние
    private bool FindOutdatedRows(CellMask clearCells, CellMask climberCells, IReadOnlyList<RectInt> foggedAreas) {
        bool areAreasChanged = _drawnAreas == null || !_drawnAreas.SequenceEqual(foggedAreas), isAny = areAreasChanged;
        System.Array.Fill(_isRowOutdated, areAreasChanged);
        for (int row = 0; row < _isRowOutdated.Length; row++) {
            if (_drawnCells.IsRowEqual(clearCells, row) && _drawnClimbers.IsRowEqual(climberCells, row)) {
                continue;
            }

            _drawnCells.CopyRow(clearCells, row);
            _drawnClimbers.CopyRow(climberCells, row);
            isAny = true;
            for (int near = Mathf.Max(0, row - 1); near <= Mathf.Min(_isRowOutdated.Length - 1, row + 1); near++) {
                _isRowOutdated[near] = true;
            }
        }

        _drawnAreas = foggedAreas;
        return isAny;
    }

    private void Upload(RowsUploader<byte> uploader, byte[] pixels, bool[] rows) {
        for (int first = System.Array.IndexOf(rows, true); first >= 0;) {
            int last = System.Array.IndexOf(rows, false, first);
            last = last < 0 ? rows.Length : last;
            uploader.Upload(pixels, first * TilesPerCell, (last - first) * TilesPerCell);
            first = last < rows.Length ? System.Array.IndexOf(rows, true, last) : -1;
        }
    }

    private void DrawRow(int row, CellMask clearCells, CellMask climberCells, IReadOnlyList<RectInt> foggedAreas) {
        if (!_isRowOutdated[row]) {
            return;
        }

        for (int i = 0; i < TilesPerCell; i++) {
            DrawTiles(row * TilesPerCell + i, clearCells, climberCells, foggedAreas);
        }
    }

    private void DrawTiles(int row, CellMask clearCells, CellMask climberCells, IReadOnlyList<RectInt> foggedAreas) {
        int start = row * _tiles.width, y = row + _tiles.y;
        System.Array.Fill(_pixels, Storeys.GetStorey(y / (float)TilesPerCell) != 0 ? (byte)0 : byte.MaxValue, start, _tiles.width);
        foreach (RectInt area in foggedAreas) {
            if (y >= area.yMin * TilesPerCell && y < area.yMax * TilesPerCell) {
                System.Array.Fill(_pixels, byte.MaxValue, start + area.xMin * TilesPerCell - _tiles.x, area.width * TilesPerCell);
            }
        }

        int cellY = Mathf.FloorToInt((float)y / TilesPerCell), sideY = y - cellY * TilesPerCell == 0 ? -1 : 1;
        for (int column = 0; column < _tiles.width; column++) {
            if (_pixels[start + column] == 0) {
                continue;
            }

            int x = column + _tiles.x, cellX = Mathf.FloorToInt((float)x / TilesPerCell), sideX = x - cellX * TilesPerCell == 0 ? -1 : 1;
            if (IsInner(clearCells, cellX, cellY, sideX, sideY) || !climberCells.IsEmpty && IsInner(climberCells, cellX, cellY, sideX, sideY)) {
                _pixels[start + column] = 0;
            }
        }
    }

    // Край тумана размыт и колышется, поэтому на границе оставляем под него полклетки
    private static bool IsInner(CellMask cells, int x, int y, int sideX, int sideY) {
        return cells.Contains(x, y) && cells.Contains(x + sideX, y) && cells.Contains(x, y + sideY) && cells.Contains(x + sideX, y + sideY);
    }

    // Новый переход начинается с того, что сейчас на экране, даже если прошлый не закончился
    private void KeepShownFog(int row) {
        if (!_isRowFading[row]) {
            return;
        }

        int start = row * TilesPerCell * _tiles.width, length = TilesPerCell * _tiles.width;
        if (_fade >= 1f) {
            System.Array.Copy(_pixels, start, _shownPixels, start, length);
            return;
        }

        // Недокончённый переход продолжается с того, что видно, даже если сама строка больше не меняется
        _isRowOutdated[row] = true;
        for (int i = start; i < start + length; i++) {
            if (_shownPixels[i] != _pixels[i]) {
                _shownPixels[i] = (byte)Mathf.RoundToInt(Mathf.Lerp(_shownPixels[i], _pixels[i], _fade));
            }
        }
    }

    // Туман живёт и на паузе, поэтому время не игровое
    public void Animate(float strength = 1f) {
        _fade = Mathf.Min(1f, _fade + Time.unscaledDeltaTime / FadeTime);
        _material.SetFloat(Blend, _fade);
        _material.SetFloat(FogTime, Time.unscaledTime);
        Color color = _tilemap.color;
        color.a *= strength;
        _renderer.color = color;
    }

    private Texture2D CreateMask() {
        Texture2D mask = new(_tiles.width, _tiles.height, TextureFormat.R8, false, true) {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        byte[] pixels = new byte[_tiles.width * _tiles.height];
        System.Array.Fill(pixels, byte.MaxValue);
        mask.SetPixelData(pixels, 0);
        mask.Apply(false);
        return mask;
    }
}
