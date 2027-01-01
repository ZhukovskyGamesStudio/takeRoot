using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Узор крупнее клетки: какой кусок рисовать, решает место клетки на карте
    [CreateAssetMenu(fileName = "PatternTile", menuName = "Scriptable Objects/PatternTile", order = 0)]
    public class PatternTile : TileBase {
        private const int PixelsPerCell = 32;

        [SerializeField]
        [Tooltip("Слева направо, снизу вверх")]
        private List<Sprite> _sprites = new();

        [SerializeField]
        [Min(1)]
        private int _width = 2;

        [SerializeField]
        [Tooltip("Весь узор одним листом вместо отдельных кусков")]
        private Texture2D _sheet;

        // Нарезано из листа, когда узор понадобился в первый раз
        private Sprite[] _pieces;

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData) {
            if (_sheet != null) {
                int columns = _sheet.width / PixelsPerCell, rows = _sheet.height / PixelsPerCell;
                Fill(GetPiece(Wrap(position.y, rows) * columns + Wrap(position.x, columns)), ref tileData);
            } else if (_sprites.Count > 0) {
                Fill(_sprites[Wrap(position.y, _sprites.Count / _width) * _width + Wrap(position.x, _width)], ref tileData);
            }
        }

        private static int Wrap(int value, int size) => (value % size + size) % size;

        private Sprite GetPiece(int index) {
            int columns = _sheet.width / PixelsPerCell;
            _pieces ??= new Sprite[columns * (_sheet.height / PixelsPerCell)];
            if (_pieces[index] == null) {
                Rect area = new(index % columns * PixelsPerCell, index / columns * PixelsPerCell, PixelsPerCell, PixelsPerCell);
                _pieces[index] = Sprite.Create(_sheet, area, Vector2.one / 2f, PixelsPerCell, 0, SpriteMeshType.FullRect);
            }

            return _pieces[index];
        }

        private static void Fill(Sprite sprite, ref TileData tileData) {
            tileData.sprite = sprite;
            tileData.color = Color.white;
            tileData.transform = Matrix4x4.identity;
            tileData.flags = TileFlags.LockColor;
            tileData.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
        }
    }
}
