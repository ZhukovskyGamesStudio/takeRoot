using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Двускатная крыша: дальний скат, конёк, ближний скат. Конёк выше стен, поэтому ближнего ската видно больше
    public static class RoofTiler {
        private const float NearSlopeShare = 0.7f;
        private const float MossChance = 0.04f;

        // Номера кусков: левый край, середина, правый край и середина со мхом
        private static readonly int[] Top = { 1, 2, 4, 3 }, Far = { 5, 6, 8, 7 }, Ridge = { 9, 10, 12, 11 }, Near = { 13, 14, 16, 15 }, Eaves = { 17, 18, 20, 19 };

        public static int GetRidgeY(RectInt cells) => cells.yMin + Mathf.RoundToInt((cells.height - 1) * NearSlopeShare);

        public static void Lay(Tilemap tilemap, RectInt cells, IReadOnlyList<Sprite> sprites) {
            System.Random random = new(cells.x * 7919 + cells.y);
            TileBase[] tiles = sprites.Select(CreateTile).ToArray();
            int ridge = GetRidgeY(cells);
            foreach (Vector2Int cell in cells.allPositionsWithin) {
                int[] row = cell.y == cells.yMin ? Eaves : cell.y == cells.yMax - 1 ? Top : cell.y == ridge ? Ridge : cell.y < ridge ? Near : Far;
                int column = cell.x == cells.xMin ? 0 : cell.x == cells.xMax - 1 ? 2 : random.Chance(MossChance) ? 3 : 1;
                tilemap.SetTile((Vector3Int)cell, tiles[row[column] - 1]);
            }
        }

        private static TileBase CreateTile(Sprite sprite) {
            UnityEngine.Tilemaps.Tile tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
            tile.sprite = sprite;
            tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
            return tile;
        }
    }
}
