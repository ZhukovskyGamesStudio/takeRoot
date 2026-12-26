using System.Collections.Generic;
using UnityEngine;

// То, что нарисовано на стене: окно или наличник двери. Когда стену срезает, остаётся полупрозрачным
public class WallDecor : MonoBehaviour {
    [SerializeField]
    private int _width;

    [field: SerializeField]
    [field: Tooltip("Пропускает свет")]
    public bool IsWindow { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Светящиеся стёкла окна, если их видно с улицы")]
    public SpriteRenderer Glow { get; private set; }

    public IEnumerable<Vector2Int> GetWallCells() {
        Vector2Int left = Vector2Int.RoundToInt(transform.position);
        for (int x = 0; x < _width; x++) {
            yield return left + Vector2Int.right * x;
        }
    }
}
