using System.Collections.Generic;
using UnityEngine;

// То, что видно на стене: окно, наличник двери, картина. Когда стену срезает, окна и двери остаются полупрозрачными
public class WallDecor : MonoBehaviour {
    [SerializeField]
    private int _width;

    [field: SerializeField]
    [field: Tooltip("Пропускает свет")]
    public bool IsWindow { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Пропадает вместе со срезанной стеной: иначе картины и шкафчики лежат поверх соседней комнаты")]
    public bool IsHiddenWithWall { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Светящиеся стёкла окна, если их видно с улицы")]
    public SpriteRenderer Glow { get; private set; }

    // Стоит не у стены: просвечивает, только пока в этих клетках кто-то есть
    public RectInt? CellsBehind { get; set; }

    public IEnumerable<Vector2Int> GetWallCells() {
        Vector2Int left = Vector2Int.RoundToInt(transform.position);
        for (int x = 0; x < _width; x++) {
            yield return left + Vector2Int.right * x;
        }
    }
}
