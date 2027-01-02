using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// Крыша над прямоугольной частью дома. Лежит на верху стен, поэтому нарисована выше самого дома
public class Roof : MonoBehaviour {
    // Свес чуть ниже верха передней стены и чуть дальше задней
    private const int EavesHeight = WallsView.FULL_WALL_HEIGHT - 1;
    // Стены верхнего этажа — под свесом, окна на них — над обоями
    public const int WallOrder = -7, WallpaperOrder = -6, GlassOrder = -5, WindowOrder = -4;

    // Плита балкона с вещами, а над ней перила
    public const int BalconyOrder = -3, RailingOrder = -2;

    private const float SideOverhang = 0.6f;
    private const float FadeTime = 0.35f;

    // Насколько видна часть дома, нарисованная поверх земли за ним, когда смотрят на эту землю
    private const float GhostAlpha = 0.22f;

    // На столько клеток растянут переход от прозрачного к целому
    private const int GhostEdge = 4;

    // Чуть ближе к камере, чем передняя стена и всё, что на ней висит
    private const float SortingShift = 0.4f, DepthShift = 0.001f;

    [SerializeField]
    private SpriteRenderer _eavesShadow;

    [SerializeField]
    [Tooltip("Образец для трубы, антенны и мансардных окон")]
    private SpriteRenderer _detail;

    [field: SerializeField]
    public Tilemap Tilemap { get; private set; }

    // Слоёв на этаж: стена, обои, стекло, рама и балкон
    public const int OrdersPerStorey = 6;

    // Сама крыша выше любого этажа
    private const int RoofStorey = int.MaxValue - 1, NothingHidden = int.MaxValue;

    private readonly List<(SpriteRenderer renderer, int storey, Vector2Int cell)> _details = new();
    private readonly List<Roof> _above = new();
    private readonly List<GameObject> _inside = new();
    private int _hiddenFrom = NothingHidden;
    private bool _isChanging;
    private float _shadowAlpha;
    private float _alpha = 1f, _ghostAlpha = 1f;

    public RectInt House { get; private set; }

    // Провод, который приходит к дальнему краю крыши и пропадает вместе с ней
    public Mesh Line { get; set; }

    // На столько клеток крыша поднята верхним этажом, который нарисован вместе с ней
    private int _lift;

    // Клетки под рисунком крыши, крайние закрыты наполовину
    public RectInt Cells => new(House.xMin - 1, House.yMin + EavesHeight + _lift, House.width + 2, House.height + 2);

    // Клетки, поверх которых нарисованы крыша и передние стены
    public RectInt CellsWithWalls => GetCellsWithWalls(false);

    public RectInt GetCellsWithWalls(bool isGhost) => new(House.xMin - 1, House.yMin, House.width + 2, (isGhost ? House.yMax : Cells.yMax) - House.yMin);

    // Земля за домом, закрытая верхними этажами и крышей
    public RectInt LandBehind => new(House.xMin - 1, House.yMax, House.width + 2, Cells.yMax - House.yMax);

    // Комнаты и задняя стена, без свеса крыши
    public RectInt CellsUnderWalls => new(House.position, House.size + Vector2Int.up * WallsView.FULL_WALL_HEIGHT);

    // Освещено небом: крыша и стена верхнего этажа
    public Rect Cover => Rect.MinMaxRect(House.xMin - 0.5f - SideOverhang, House.yMin + EavesHeight, House.xMax - 0.5f + SideOverhang,
        IsGhost ? House.yMax : House.yMax + WallsView.FULL_WALL_HEIGHT + _lift);

    // У просвечивающей крыши то же самое, кроме клеток, над которыми она прозрачная: там свет комнат и земли за домом
    public IEnumerable<Rect> Covers {
        get {
            yield return Cover;
            if (!IsGhost) {
                yield break;
            }

            RectInt land = LandBehind;
            for (int x = land.xMin; x < land.xMax; x++) {
                int from = land.yMin;
                for (int y = land.yMin; y <= land.yMax; y++) {
                    if (y < land.yMax && !_seeThrough.Contains(new Vector2Int(x, y))) {
                        continue;
                    }

                    if (y > from) {
                        yield return Rect.MinMaxRect(x - 0.5f, from - 0.5f, x + 0.5f, y - 0.5f);
                    }

                    from = y + 1;
                }
            }
        }
    }

    public bool IsTransparent { get; set; }

    // Просвечивает только над разведанной землёй за домом. Комнаты остаются закрыты
    public bool IsGhost { get; private set; }

    // Клетки за домом, над которыми он просвечивает
    private readonly HashSet<Vector2Int> _seeThrough = new();

    // Насколько клетка прозрачна: у неразведанной земли почти нет, дальше полностью
    private readonly Dictionary<Vector2Int, float> _clearness = new();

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

    // У плоской крыши под краем виден торец плиты, тень начинается под ним
    public void LowerShadow(float height) {
        _eavesShadow.transform.position += Vector3.down * height;
    }

    public void AddDetail(Sprite sprite, Vector2Int position) {
        AddPart(sprite, new Vector3(position.x, position.y), _detail.sortingOrder, Color.white, RoofStorey);
    }

    public void AddShadow(Sprite sprite, Vector2 position) {
        AddPart(sprite, position, _detail.sortingOrder, Color.white, RoofStorey);
    }

    // Клетки под тем, что уже стоит на крыше
    public IEnumerable<RectInt> DetailCells => _details.Where(d => d.storey == RoofStorey && d.renderer.sprite != null).Select(d => {
        Vector2Int from = Vector2Int.FloorToInt(d.renderer.bounds.min), to = Vector2Int.CeilToInt(d.renderer.bounds.max);
        return new RectInt(from, to - from);
    });

    // Кусок верхнего этажа: пропадает вместе с крышей
    public void AddPart(Sprite sprite, Vector3 position, int order, Color color, int storey, bool isFlipped = false) {
        SpriteRenderer part = Instantiate(_detail, position, Quaternion.identity, transform);
        part.sprite = sprite;
        part.sortingOrder = order;
        part.color = color;
        part.flipX = isFlipped;
        part.gameObject.SetActive(true);
        _details.Add((part, storey, Vector2Int.RoundToInt(part.bounds.center)));
    }

    // Перила лестницы ближе к нам, чем тот, кто по ней идёт, и поэтому ближе крыши: под закрытой крышей их убирают
    public void AddInside(GameObject part) {
        _inside.Add(part);
        part.SetActive(IsOpen);
    }

    // Крыша, которую видно с улицы, и та, под которую заглядывают с этажа storey, — одна и та же
    public void CopyLookOf(Roof other, int storey) {
        other._above.Add(this);
        Vector3Int shift = (Vector3Int)(Cells.position - other.Cells.position);
        _eavesShadow.transform.position = other._eavesShadow.transform.position + shift;
        List<TileChangeData> tiles = new();
        foreach (Vector2Int cell in other.Cells.allPositionsWithin) {
            Vector3Int from = (Vector3Int)cell;
            if (other.Tilemap.GetTile(from) is { } tile) {
                tiles.Add(new TileChangeData(from + shift, tile, other.Tilemap.GetColor(from), Matrix4x4.identity));
            }
        }

        // Разом: по одной клетке на девятиэтажку уходили сотни миллисекунд
        Tilemap.SetTiles(tiles.ToArray(), true);

        foreach ((SpriteRenderer detail, int detailStorey, _) in other._details.Where(d => d.storey > storey)) {
            AddPart(detail.sprite, detail.transform.position + shift, detail.sortingOrder, detail.color, detailStorey, detail.flipX);
        }
    }

    // explored — что на карте уже открыто. Над неразведанным дом остаётся как был, иначе на его месте зиял бы туман
    public void ShowGhost(bool isGhost, CellMask explored) {
        IsGhost = isGhost;
        if (!isGhost) {
            return;
        }

        List<Vector2Int> added = new();
        foreach (Vector2Int cell in LandBehind.allPositionsWithin) {
            if (explored.Contains(cell) && _seeThrough.Add(cell)) {
                added.Add(cell);
            }
        }

        if (added.Count > 0) {
            _isChanging = true;
            SoftenEdge(added);
        }
    }

    private void SoftenEdge(List<Vector2Int> added) {
        HashSet<Vector2Int> changed = new();
        foreach (Vector2Int cell in added) {
            foreach (Vector2Int near in AroundCell(cell)) {
                if (_seeThrough.Contains(near)) {
                    changed.Add(near);
                }
            }
        }

        foreach (Vector2Int cell in changed) {
            _clearness[cell] = GetClearness(cell);
        }
    }

    private float GetClearness(Vector2Int cell) {
        float distance = GhostEdge;
        foreach (Vector2Int near in AroundCell(cell)) {
            if (LandBehind.Contains(near) && !_seeThrough.Contains(near)) {
                distance = Mathf.Min(distance, Vector2Int.Distance(cell, near));
            }
        }

        return distance / GhostEdge;
    }

    private static RectInt.PositionEnumerator AroundCell(Vector2Int cell) =>
        new RectInt(cell.x - GhostEdge + 1, cell.y - GhostEdge + 1, 2 * GhostEdge - 1, 2 * GhostEdge - 1).allPositionsWithin;

    // Когда показан верхний этаж, под ним видно улицу: дом на ней стоит до этого этажа, а выше разобран
    public void Animate(int shownStorey) {
        bool isSeenFromAbove = shownStorey > 0 && shownStorey <= _above.Count;
        int hiddenFrom = isSeenFromAbove ? _above[shownStorey - 1].IsTransparent ? shownStorey : NothingHidden : IsTransparent ? 0 : NothingHidden;
        if (hiddenFrom != _hiddenFrom) {
            _hiddenFrom = hiddenFrom;
            _isChanging = true;
        }

        if (!_isChanging && Mathf.Approximately(_ghostAlpha, TargetGhostAlpha)) {
            return;
        }

        float step = Time.unscaledDeltaTime / FadeTime;
        _alpha = Mathf.MoveTowards(_alpha, GetTargetAlpha(RoofStorey), step);
        _isChanging = !Mathf.Approximately(_alpha, GetTargetAlpha(RoofStorey));
        AnimateGhost(step);
        Tilemap.color = new Color(1f, 1f, 1f, _alpha);
        SetAlpha(_eavesShadow, _shadowAlpha * _alpha);
        if (Line != null) {
            Line.colors = Line.colors.Select(c => new Color(c.r, c.g, c.b, _alpha * _ghostAlpha)).ToArray();
        }

        foreach (GameObject part in _inside) {
            part.SetActive(IsOpen);
        }

        foreach ((SpriteRenderer detail, int storey, Vector2Int cell) in _details) {
            float target = GetTargetAlpha(storey) * (IsGhost && _clearness.TryGetValue(cell, out float clearness) ? Mathf.Lerp(1f, GetGhostAlpha(detail), clearness) : 1f);
            float alpha = Mathf.MoveTowards(detail.color.a, target, step);
            _isChanging |= !Mathf.Approximately(alpha, target);
            SetAlpha(detail, alpha);
        }

        if (!IsGhost && !_isChanging && Mathf.Approximately(_ghostAlpha, 1f)) {
            _seeThrough.Clear();
            _clearness.Clear();
        }
    }

    // Голая стена под обоями просвечивала бы сквозь них своим цветом
    private static float GetGhostAlpha(SpriteRenderer detail) =>
        detail.sortingOrder <= WallOrder && (WallOrder - detail.sortingOrder) % OrdersPerStorey == 0 ? 0f : GhostAlpha;

    private float TargetGhostAlpha => IsGhost ? GhostAlpha : 1f;

    private void AnimateGhost(float step) {
        _ghostAlpha = Mathf.MoveTowards(_ghostAlpha, TargetGhostAlpha, step);
        foreach ((Vector2Int cell, float clearness) in _clearness) {
            Vector3Int position = (Vector3Int)cell;
            if (!Tilemap.HasTile(position)) {
                continue;
            }

            Color color = Tilemap.GetColor(position);
            float alpha = Mathf.Lerp(1f, _ghostAlpha, clearness);
            if (!Mathf.Approximately(color.a, alpha)) {
                color.a = alpha;
                Tilemap.SetTileFlags(position, TileFlags.None);
                Tilemap.SetColor(position, color);
            }
        }
    }

    // Виден сам этаж под крышей, а не фасад под верхним этажом
    private bool IsOpen => _hiddenFrom == 0 && _alpha < 0.5f;

    private float GetTargetAlpha(int storey) => storey >= _hiddenFrom ? 0f : 1f;

    private static void SetAlpha(SpriteRenderer renderer, float alpha) {
        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }
}
