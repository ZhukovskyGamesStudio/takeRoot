using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// Крыша над прямоугольной частью дома. Лежит на верху стен, поэтому нарисована выше самого дома
public class Roof : MonoBehaviour {
    // Свес чуть ниже верха передней стены и чуть дальше задней
    private const int EavesHeight = WallsView.FULL_WALL_HEIGHT - 1;
    // Стены верхнего этажа — под свесом, окна на них — над обоями
    public const int WallOrder = -6, WallpaperOrder = -5, GlassOrder = -4, WindowOrder = -3;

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

    // На столько клеток крыша поднята верхним этажом, который нарисован вместе с ней
    private int _lift;

    // Клетки под рисунком крыши, крайние закрыты наполовину
    public RectInt Cells => new(House.xMin - 1, House.yMin + EavesHeight + _lift, House.width + 2, House.height + 2);

    // Клетки, поверх которых нарисованы крыша и передние стены
    public RectInt CellsWithWalls => new(House.xMin - 1, House.yMin, House.width + 2, Cells.yMax - House.yMin);

    // Комнаты и задняя стена, без свеса крыши
    public RectInt CellsUnderWalls => new(House.position, House.size + Vector2Int.up * WallsView.FULL_WALL_HEIGHT);

    // Освещено небом: крыша и стена верхнего этажа
    public Rect Cover => Rect.MinMaxRect(House.xMin - 0.5f - SideOverhang, House.yMin + EavesHeight, House.xMax - 0.5f + SideOverhang,
        House.yMax + WallsView.FULL_WALL_HEIGHT + _lift);

    public bool IsTransparent { get; set; }

    public void Init(RectInt house, int lift = 0) {
        House = house;
        _lift = lift;
        // Крыша большей части дома перекрывает край крыши пристройки
        transform.position = new Vector3(house.xMin, house.yMin - SortingShift - house.height * DepthShift);
        Tilemap.transform.position = Vector3.zero;
        _eavesShadow.size = new Vector2(house.width, _eavesShadow.size.y);
        _eavesShadow.transform.position = new Vector3(house.xMin + (house.width - 1) / 2f, Cells.yMin);
        _shadowAlpha = _eavesShadow.color.a;
        _detail.gameObject.SetActive(false);
    }

    public void AddDetail(Sprite sprite, Vector2Int position) {
        AddPart(sprite, new Vector3(position.x, position.y), _detail.sortingOrder, Color.white);
    }

    // Кусок верхнего этажа: пропадает вместе с крышей
    public void AddPart(Sprite sprite, Vector3 position, int order, Color color, bool isFlipped = false) {
        SpriteRenderer part = Instantiate(_detail, position, Quaternion.identity, transform);
        part.sprite = sprite;
        part.sortingOrder = order;
        part.color = color;
        part.flipX = isFlipped;
        part.gameObject.SetActive(true);
        _details.Add(part);
    }

    // Крыша, которую видно с улицы, и та, под которую заглядывают со второго этажа, — одна и та же
    public void CopyLookOf(Roof other) {
        Vector3Int shift = (Vector3Int)(Cells.position - other.Cells.position);
        foreach (Vector2Int cell in other.Cells.allPositionsWithin) {
            Vector3Int from = (Vector3Int)cell;
            Tilemap.SetTile(from + shift, other.Tilemap.GetTile(from));
            Tilemap.SetColor(from + shift, other.Tilemap.GetColor(from));
        }

        foreach (SpriteRenderer detail in other._details) {
            AddPart(detail.sprite, detail.transform.position + shift, detail.sortingOrder, detail.color, detail.flipX);
        }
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
