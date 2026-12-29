using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Tilemaps;

// Один слой тумана: маска в полклетки, по которой шейдер рисует цельное облако с пикселем обычного размера
public class FogLayerView {
    private const int TilesPerCell = FogOfWarService.TILES_PER_CELL;
    private const float FadeTime = 0.6f;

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
        _material = new Material(material);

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
        Parallel.For(0, _tiles.height, row => DrawRow(row, clearCells, climberCells, foggedAreas));
        _previousMask.SetPixelData(_shownPixels, 0);
        _previousMask.Apply(false);
        _mask.SetPixelData(_pixels, 0);
        _mask.Apply(false);
        _material.SetTexture(Mask, _mask);
        _material.SetTexture(PreviousMask, _previousMask);
        _fade = 0f;
        // Сразу, а не в следующем кадре: иначе новая маска на кадр покажется целиком
        _material.SetFloat(Blend, _fade);
    }

    private void DrawRow(int row, CellMask clearCells, CellMask climberCells, IReadOnlyList<RectInt> foggedAreas) {
        int start = row * _tiles.width, y = row + _tiles.y;
        KeepShownFog(start);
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
    private void KeepShownFog(int start) {
        if (_fade >= 1f) {
            System.Array.Copy(_pixels, start, _shownPixels, start, _tiles.width);
            return;
        }

        for (int i = start; i < start + _tiles.width; i++) {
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
