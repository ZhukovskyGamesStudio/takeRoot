using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// Крыша над прямоугольной частью дома. Лежит на верху стен, поэтому нарисована выше самого дома
public class Roof : MonoBehaviour {
    // Свес чуть ниже верха передней стены и чуть дальше задней
    private const int EavesHeight = WallsView.FULL_WALL_HEIGHT - 1;
    private const float SideOverhang = 0.6f;
    private const float FadeTime = 0.35f;

    // Чуть ближе к камере, чем передняя стена и всё, что на ней висит
    private const float SortingShift = 0.4f, DepthShift = 0.001f;

    [SerializeField]
    private SpriteRenderer _eavesShadow;

    [SerializeField]
    [Tooltip("Образец для трубы, антенны и мансардных окон")]
    private SpriteRenderer _detail;

    [field: SerializeField]
    public Tilemap Tilemap { get; private set; }

    private readonly List<SpriteRenderer> _details = new();
    private float _shadowAlpha;
    private float _alpha = 1f;

    public RectInt House { get; private set; }

    // Клетки под рисунком крыши, крайние закрыты наполовину
    public RectInt Cells => GetCells(House);

    public Rect Cover => Rect.MinMaxRect(House.xMin - 0.5f - SideOverhang, House.yMin + EavesHeight, House.xMax - 0.5f + SideOverhang,
        House.yMax + WallsView.FULL_WALL_HEIGHT);

    public bool IsTransparent { get; set; }

    public static RectInt GetCells(RectInt house) => new(house.xMin - 1, house.yMin + EavesHeight, house.width + 2, house.height + 2);

    public void Init(RectInt house) {
        House = house;
        // Крыша большей части дома перекрывает край крыши пристройки
        transform.position = new Vector3(house.xMin, house.yMin - SortingShift - house.height * DepthShift);
        Tilemap.transform.position = Vector3.zero;
        _eavesShadow.size = new Vector2(house.width, _eavesShadow.size.y);
        _eavesShadow.transform.position = new Vector3(house.xMin + (house.width - 1) / 2f, Cover.yMin);
        _shadowAlpha = _eavesShadow.color.a;
        _detail.gameObject.SetActive(false);
    }

    public void AddDetail(Sprite sprite, Vector2Int position) {
        SpriteRenderer detail = Instantiate(_detail, new Vector3(position.x, position.y), Quaternion.identity, transform);
        detail.sprite = sprite;
        detail.gameObject.SetActive(true);
        _details.Add(detail);
    }

    public void Animate() {
        float target = IsTransparent ? 0f : 1f;
        if (Mathf.Approximately(_alpha, target)) {
            return;
        }

        _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime / FadeTime);
        Tilemap.color = new Color(1f, 1f, 1f, _alpha);
        SetAlpha(_eavesShadow, _shadowAlpha * _alpha);
        foreach (SpriteRenderer detail in _details) {
            SetAlpha(detail, _alpha);
        }
    }

    private static void SetAlpha(SpriteRenderer renderer, float alpha) {
        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }
}
