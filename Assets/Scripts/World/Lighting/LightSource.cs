using UnityEngine;

// Прибор, который освещает комнату, пока его объект включён
public class LightSource : MonoBehaviour {
    [field: SerializeField]
    public Color Color { get; private set; } = Color.white;

    [field: SerializeField]
    [field: Min(1)]
    public float Radius { get; private set; } = 6f;

    [SerializeField]
    [Tooltip("Светильник на стене: ярче всего стена вокруг него, пол дальше от лампы и темнее")]
    private bool _isOnWall;

    private GridObject _gridObject;

    // Светящаяся часть нарисована высоко и может оказаться поверх стены, а свет идёт от места прибора на полу
    public Vector2 Origin => Wall is { } wall ? wall + Vector2.down
        : _gridObject == null ? transform.position
        : (Vector2)_gridObject.transform.position + Vector2.right * (_gridObject.SizeX - 1) / 2f;

    // Клетка стены, на которой висит светильник
    public Vector2Int? Wall { get; private set; }

    // Над полом у стены
    public float Height => Wall is { } wall ? transform.position.y - (wall.y - 0.5f) : 0f;

    // Для ламп без своего префаба. Вызывать, пока объект выключен
    public void Init(Color color, float radius) {
        Color = color;
        Radius = radius;
    }

    private void Awake() {
        _gridObject = GetComponentInParent<GridObject>(true);
        if (_isOnWall) {
            Wall = Vector2Int.RoundToInt(GetComponentInParent<WallDecor>(true).transform.position);
        }
    }

    private void OnEnable() {
        ActiveObjects<LightSource>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<LightSource>.Remove(this);
    }
}
