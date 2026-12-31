using System.Collections.Generic;
using UnityEngine;

// Окно в боковой стене: её саму не видно, рисовать нечего, но свет через неё проходит
public class SideWindow : MonoBehaviour {
    private RectInt _cells;

    public IEnumerable<Vector2Int> Cells {
        get {
            foreach (Vector2Int cell in _cells.allPositionsWithin) {
                yield return cell;
            }
        }
    }

    public void Init(RectInt cells) {
        _cells = cells;
        transform.position = new Vector3(cells.x, cells.y);
    }
}
