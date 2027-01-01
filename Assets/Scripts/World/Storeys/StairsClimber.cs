using UnityEngine;
using UnityEngine.Rendering;

// Как существо идёт по лестнице: по дуге ступеней, поверх её рисунка, медленнее обычного шага
public class StairsClimber {
    private const float StepsInStairs = 8f, StepsInDouble = 12f;
    public const int OrderOnStairs = 1;

    private readonly Transform _transform;
    private readonly SortingGroup _sorting;
    private int _order;
    private Vector2 _from, _to;

    // С лестницы существо видит то же, что с её начала: сама лестница нарисована поверх соседней комнаты
    public Vector2Int? Cell { get; private set; }

    public StairsClimber(Transform transform) {
        _transform = transform;
        _sorting = transform.GetComponentInChildren<SortingGroup>();
    }

    public static float GetDuration(Vector2 from, Vector2 to, float stepTime) => stepTime * (Storeys.IsDoubleStairs(from, to) ? StepsInDouble : Storeys.IsStairsStep(from, to) ? StepsInStairs : 1f);

    public void Begin(Vector2 from, Vector2 to) {
        End();
        if (!Storeys.IsStairsStep(from, to)) {
            return;
        }

        Cell = Vector2Int.RoundToInt(from);
        _from = from;
        _to = to;
        if (_sorting != null) {
            _order = _sorting.sortingOrder;
            _sorting.sortingOrder = OrderOnStairs;
        }
    }

    // Прогресс равномерный: ступени одинаковые
    public bool TryMove(float progress) {
        if (Cell == null) {
            return false;
        }

        _transform.position = Storeys.GetPositionOnStairs(_from, _to, progress);
        return true;
    }

    public void End() {
        if (Cell == null) {
            return;
        }

        Cell = null;
        if (_sorting != null) {
            _sorting.sortingOrder = _order;
        }
    }
}
