using UnityEngine;

// Прибор, который освещает комнату, пока его объект включён
public class LightSource : MonoBehaviour {
    [field: SerializeField]
    public Color Color { get; private set; } = Color.white;

    [field: SerializeField]
    [field: Min(1)]
    public float Radius { get; private set; } = 6f;

    private GridObject _gridObject;

    // Светящаяся часть нарисована высоко и может оказаться поверх стены, а свет идёт от места прибора на полу
    public Vector2 Origin => _gridObject == null
        ? transform.position
        : (Vector2)_gridObject.transform.position + Vector2.right * (_gridObject.SizeX - 1) / 2f;

    // Для ламп без своего префаба. Вызывать, пока объект выключен
    public void Init(Color color, float radius) {
        Color = color;
        Radius = radius;
    }

    private void Awake() {
        _gridObject = GetComponentInParent<GridObject>(true);
    }

    private void OnEnable() {
        ActiveObjects<LightSource>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<LightSource>.Remove(this);
    }
}
