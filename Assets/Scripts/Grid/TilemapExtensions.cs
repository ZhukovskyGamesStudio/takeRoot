using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class TilemapExtensions {
    // Одним запросом на весь тайлмап: спрашивать каждую клетку района по отдельности слишком долго
    public static IEnumerable<(Vector3Int position, TileBase tile)> GetExistingTiles(this Tilemap tilemap) {
        BoundsInt bounds = tilemap.cellBounds;
        TileBase[] tiles = tilemap.GetTilesBlock(bounds);
        for (int i = 0; i < tiles.Length; i++) {
            if (tiles[i] is not null) {
                yield return (bounds.min + new Vector3Int(i % bounds.size.x, i / bounds.size.x % bounds.size.y, i / (bounds.size.x * bounds.size.y)), tiles[i]);
            }
        }
    }
}
