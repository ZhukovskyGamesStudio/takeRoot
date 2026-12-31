using System.Linq;
using UnityEngine;

// Лестница в доме: связывает клетку у нижней ступени с клеткой у верхней
public class Stairs : MonoBehaviour {
    // Подняться дольше, чем пройти столько же по полу
    public const float PathCost = 14f;

    public Vector2Int Foot { get; private set; }
    public Vector2Int Top { get; private set; }

    public void Init(Vector2Int foot, Vector2Int top) {
        Foot = foot;
        Top = top;
    }

    // Марш посреди комнаты просвечивает весь, а не только верхней половиной, и лишь когда за ним кто-то стоит
    public void FadeWhole(RectInt behind) {
        WallDecor upper = GetComponentInChildren<WallDecor>(true);
        foreach (Transform part in transform.Cast<Transform>().Where(t => t != upper.transform).ToList()) {
            part.SetParent(upper.transform, true);
        }

        upper.CellsBehind = behind;
    }
}
