using UnityEngine;
using UnityEngine.Tilemaps;

// Стена над проёмом. Обычный тайл не предупреждает соседей о своём появлении, и у стен рядом оставался бы виден торец
[CreateAssetMenu(fileName = "LintelTile", menuName = "Scriptable Objects/LintelTile", order = 0)]
public class LintelTile : UnityEngine.Tilemaps.Tile {
    public override void RefreshTile(Vector3Int position, ITilemap tilemap) {
        for (int x = -1; x <= 1; x++) {
            for (int y = -1; y <= 1; y++) {
                tilemap.RefreshTile(position + new Vector3Int(x, y));
            }
        }
    }
}
