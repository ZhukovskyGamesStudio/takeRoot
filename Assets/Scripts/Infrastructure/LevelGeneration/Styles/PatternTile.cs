using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Узор крупнее клетки: какой кусок рисовать, решает место клетки на карте
    [CreateAssetMenu(fileName = "PatternTile", menuName = "Scriptable Objects/PatternTile", order = 0)]
    public class PatternTile : TileBase {
        [SerializeField]
        [Tooltip("Слева направо, снизу вверх")]
        private List<Sprite> _sprites = new();

        [SerializeField]
        [Min(1)]
        private int _width = 2;

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData) {
            if (_sprites.Count == 0) {
                return;
            }

            int height = _sprites.Count / _width;
            int x = (position.x % _width + _width) % _width, y = (position.y % height + height) % height;
            tileData.sprite = _sprites[y * _width + x];
            tileData.color = Color.white;
            tileData.transform = Matrix4x4.identity;
            tileData.flags = TileFlags.LockColor;
            tileData.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
        }
    }
}
