using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Выкладывает на сцену посчитанную траву: земля одной картинкой, травинки тайлами. Объект на каждую клетку загружался бы минуту
    public class GroundTiler {
        private const float PixelsPerCell = 32f;

        private readonly Dictionary<GrassKind, TileBase[]> _tiles;

        public GroundTiler(LevelGenerationConfig config) {
            _tiles = config.GrassTiles.ToDictionary(g => g.Kind, g => g.Sprites.Select(CreateTile).ToArray());
        }

        public void DrawGrass(SpriteRenderer renderer, GrassPainter grass, RectInt area) {
            Texture2D texture = new(grass.Width, grass.Height, TextureFormat.RGB565, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "GrassGround" };
            texture.SetPixelData(grass.Pixels, 0);
            texture.Apply(false, true);
            renderer.sprite = Sprite.Create(texture, new Rect(0f, 0f, grass.Width, grass.Height), Vector2.zero, GrassPainter.PixelsPerCell, 0, SpriteMeshType.FullRect);
            // Центр клетки в целой точке
            renderer.transform.position = new Vector3(area.xMin - 0.5f, area.yMin - 0.5f);
        }

        public void ScatterTufts(Tilemap tilemap, List<GrassTuft> tufts) {
            TileChangeData[] changes = new TileChangeData[tufts.Count];
            for (int i = 0; i < tufts.Count; i++) {
                GrassTuft tuft = tufts[i];
                TileBase[] variants = _tiles[tuft.Kind];
                Matrix4x4 place = Matrix4x4.TRS((Vector2)tuft.Shift / PixelsPerCell, Quaternion.identity, new Vector3(tuft.IsFlipped ? -1f : 1f, 1f, 1f));
                changes[i] = new TileChangeData((Vector3Int)tuft.Cell, variants[tuft.Number % variants.Length], Color.white, place);
            }

            tilemap.SetTiles(changes, true);
        }

        private static TileBase CreateTile(Sprite sprite) {
            // Имя Tile занято старым классом
            UnityEngine.Tilemaps.Tile tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
            tile.sprite = sprite;
            tile.flags = TileFlags.None;
            tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
            return tile;
        }
    }
}
