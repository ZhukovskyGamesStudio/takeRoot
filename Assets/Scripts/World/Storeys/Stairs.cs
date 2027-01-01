using UnityEngine;

// Лестница в доме: связывает клетку у нижней ступени с клеткой у верхней
public class Stairs : MonoBehaviour {
    // Подняться дольше, чем пройти столько же по полу
    public const float PathCost = 14f;

    public Vector2Int Foot { get; private set; }
    public Vector2Int Top { get; private set; }

    // Где на экране площадка между маршами, сразу за клетками лестницы
    public RectInt Landing { get; private set; }

    public void Init(Vector2Int foot, Vector2Int top, RectInt landing = default) {
        Foot = foot;
        Top = top;
        Landing = landing;
    }
}
