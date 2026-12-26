using System.Collections.Generic;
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

        Draw(new HashSet<Vector2Int>(), System.Array.Empty<RectInt>());
        _fade = 1f;
    }

    // Там, где лежат вторые этажи, туман закрывает только foggedAreas в клетках: между домами видно улицу внизу
    public void Draw(HashSet<Vector2Int> clearTiles, IEnumerable<RectInt> foggedAreas) {
        KeepShownFog();
        int groundRows = 0;
        while (groundRows < _tiles.height && !Storeys.IsUpper((groundRows + _tiles.y) / (float)TilesPerCell)) {
            groundRows++;
        }

        int groundSize = groundRows * _tiles.width;
        System.Array.Fill(_pixels, byte.MaxValue, 0, groundSize);
        System.Array.Clear(_pixels, groundSize, _pixels.Length - groundSize);
        foreach (RectInt area in foggedAreas) {
            for (int y = area.yMin * TilesPerCell; y < area.yMax * TilesPerCell; y++) {
                System.Array.Fill(_pixels, byte.MaxValue, (y - _tiles.y) * _tiles.width + area.xMin * TilesPerCell - _tiles.x, area.width * TilesPerCell);
            }
        }

        foreach (Vector2Int tile in clearTiles) {
            if (_tiles.Contains(tile)) {
                _pixels[(tile.y - _tiles.y) * _tiles.width + tile.x - _tiles.x] = 0;
            }
        }

        _mask.SetPixelData(_pixels, 0);
        _mask.Apply(false);
        _material.SetTexture(Mask, _mask);
        _material.SetTexture(PreviousMask, _previousMask);
        _fade = 0f;
        // Сразу, а не в следующем кадре: иначе новая маска на кадр покажется целиком
        _material.SetFloat(Blend, _fade);
    }

    // Новый переход начинается с того, что сейчас на экране, даже если прошлый не закончился
    private void KeepShownFog() {
        for (int i = 0; i < _pixels.Length; i++) {
            _shownPixels[i] = (byte)Mathf.RoundToInt(Mathf.Lerp(_shownPixels[i], _pixels[i], _fade));
        }

        _previousMask.SetPixelData(_shownPixels, 0);
        _previousMask.Apply(false);
    }

    // Туман живёт и на паузе, поэтому время не игровое
    public void Animate() {
        _fade = Mathf.Min(1f, _fade + Time.unscaledDeltaTime / FadeTime);
        _material.SetFloat(Blend, _fade);
        _material.SetFloat(FogTime, Time.unscaledTime);
        _renderer.color = _tilemap.color;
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
