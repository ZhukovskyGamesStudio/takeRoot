using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AYellowpaper.SerializedCollections;
using Cysharp.Threading.Tasks;
using LevelGeneration;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Карта города в меню: по ней выбирают квартал, в который войти
public class CityMapPanel : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IScrollHandler {
    private const int MetersPerPixel = 5;
    private const float MaxZoom = 3f;

    // Куда войти пока нельзя, то темнее
    private const float ClosedBrightness = 0.55f;

    private const float FaintRow = 0.45f;
    private const float HostDecidesWidth = 400f;
    private const float LegendRow = 28f, LegendGap = 10f, SwatchSize = 14f;

    private static readonly Dictionary<NetworkKind, string> NetworkNames = new() {
        { NetworkKind.Heat, "тепло" }, { NetworkKind.MidVoltage, "ток 10 кВ" }, { NetworkKind.ColdWater, "вода" }, { NetworkKind.Sewer, "канализация" }, { NetworkKind.Storm, "ливнёвка" },
        { NetworkKind.Gas, "газ" }, { NetworkKind.Telecom, "связь" }, { NetworkKind.HighVoltage, "ЛЭП 110 кВ" }
    };

    [SerializeField]
    private RawImage _map;

    [SerializeField]
    private RectTransform _hoverFrame, _selectedFrame;

    [SerializeField]
    private TextMeshProUGUI _description;

    [SerializeField]
    private Button _enterButton, _newCityButton, _closeButton;

    // Значки станций, 24 на 24. Без значка на карте остаётся закрашенный участок
    [SerializeField]
    private SerializedDictionary<FacilityKind, Sprite> _facilityIcons;

    private readonly List<GameObject> _facilityMarks = new();
    private readonly Dictionary<NetworkKind, CanvasGroup> _legendRows = new();

    // Карта с каждой сетью рисуется, когда её впервые выбрали
    private readonly Dictionary<NetworkKind, Texture2D> _networkMaps = new();
    private Texture2D _plainMap;
    private Color32[] _basePixels;
    private CityMapPainter _painter;
    private GameObject _legend;
    private bool _hasNetworks;
    private NetworkKind _network = NetworkKind.Heat;
    private CityPlan _city;
    private HashSet<CityBlock> _open;
    private CityBlock _selected;
    private BlockFrame _hover, _selection;
    private int _seed;
    private bool _isLoading;

    // Карта открыта вдвоём: город и квартал общие, входит хост
    private bool _isShared, _hasShownEntering;
    private TextMeshProUGUI _hostDecides;

    private static SelectRaceNetworkData Shared => NetworkDataHolder.Instance.SelectRaceData;
    private static bool IsHost => NetworkManager.Singleton.IsHost;

    private void Awake() {
        _enterButton.onClick.AddListener(Enter);
        _newCityButton.onClick.AddListener(CreateNewCity);
        _closeButton.onClick.AddListener(Close);
        _hover = new BlockFrame(_hoverFrame, MetersPerPixel);
        _selection = new BlockFrame(_selectedFrame, MetersPerPixel);
        CreateNetworksButton();
    }

    public void Open() {
        gameObject.SetActive(true);
        // Вдвоём могли смотреть чужой город
        int seed = CityStorage.LoadSeed();
        if (_city == null || _seed != seed) {
            Load(seed);
        }
    }

    public void OpenShared() {
        if (_isShared) {
            return;
        }

        _isShared = true;
        gameObject.SetActive(true);
        Select(null);
        if (IsHost && Shared.CitySeed.Value < 0) {
            NetworkDataHolder.Instance.SelectCity(CityStorage.LoadSeed());
        }

        if (_hostDecides == null) {
            CreateHostDecides();
        }

        SetButtons(IsHost);
    }

    public void CloseShared() {
        if (!_isShared) {
            return;
        }

        _isShared = _hasShownEntering = false;
        SetButtons(true);
        _closeButton.interactable = true;
        _newCityButton.interactable = !_isLoading;
        gameObject.SetActive(false);
    }

    private void Close() {
        if (_isShared) {
            // Передумал один — оба возвращаются к выбору расы
            NetworkDataHolder.Instance.SetClientReadyServerRpc(IsHost ? 1 : 2, false);
        } else {
            gameObject.SetActive(false);
        }
    }

    private void SetButtons(bool canEnter) {
        _enterButton.gameObject.SetActive(canEnter);
        _newCityButton.gameObject.SetActive(canEnter);
        if (_hostDecides != null) {
            _hostDecides.gameObject.SetActive(!canEnter);
        }
    }

    // На месте кнопок, которых у второго игрока нет
    private void CreateHostDecides() {
        _hostDecides = Instantiate(_description, transform);
        RectTransform place = _hostDecides.rectTransform, enter = (RectTransform)_enterButton.transform;
        place.anchorMin = enter.anchorMin;
        place.anchorMax = enter.anchorMax;
        place.pivot = enter.pivot;
        place.sizeDelta = new Vector2(HostDecidesWidth, enter.sizeDelta.y);
        place.anchoredPosition = (enter.anchoredPosition + ((RectTransform)_newCityButton.transform).anchoredPosition) / 2f;
        _hostDecides.alignment = TextAlignmentOptions.Center;
        _hostDecides.SetLocalized("войти решает хост");
    }

    private void Update() {
        if (!_isShared || _isLoading || Shared.CitySeed.Value < 0) {
            return;
        }

        if (_city == null || _seed != Shared.CitySeed.Value) {
            Load(Shared.CitySeed.Value);
            return;
        }

        CityBlock block = Shared.Block.Value == SelectRaceNetworkData.NoBlock ? null : _city.Blocks[Shared.Block.Value % CityPiece.KindStep - 1];
        if (_selected != block) {
            Select(block);
        }

        if (Shared.IsEntering.Value && !_hasShownEntering) {
            _hasShownEntering = true;
            _enterButton.interactable = _newCityButton.interactable = _closeButton.interactable = false;
            _description.SetLocalized("Собираю город...");
        }
    }

    private void CreateNewCity() {
        int seed = CityStorage.GetNewSeed();
        CityStorage.SaveSeed(seed);
        if (_isShared) {
            NetworkDataHolder.Instance.SelectCity(seed);
        } else {
            Load(seed);
        }
    }

    private async void Load(int seed) {
        if (_isLoading) {
            return;
        }

        _isLoading = true;
        _seed = seed;
        Select(null);
        _hover.Clear();
        _selection.Clear();
        _newCityButton.interactable = false;
        _description.SetLocalized("Собираю город...");
        try {
            _city = await CityStorage.GetAsync(seed);
            _open = _city.Blocks.Where(b => CityCells.IsOpen(_city, b)).ToHashSet();
            CityMapPainter painter = new(_city, MetersPerPixel);
            (Color32[] map, Color32[] plain) = await Task.Run(() => {
                Color32[] pixels = DimClosedBlocks(painter.Paint(), painter.Size.x);
                return (pixels, painter.PaintUtilities(pixels, null));
            });
            // Пока считали, из меню могли выйти
            if (this != null) {
                _painter = painter;
                _basePixels = map;
                Show(plain, painter.Size);
            }
        } catch (System.Exception e) {
            Debug.LogException(e);
        } finally {
            _isLoading = false;
        }
    }

    private void Show(Color32[] plain, Vector2Int size) {
        DestroyMaps();
        _plainMap = CreateTexture(plain, size);
        ShowNetworks(_hasNetworks);
        _map.color = Color.white;
        _map.rectTransform.sizeDelta = size;
        _map.rectTransform.localScale = Vector3.one;
        _map.rectTransform.anchoredPosition = -(_city.Center / MetersPerPixel - (Vector2)size / 2f);
        AddFacilityMarks();
        _newCityButton.interactable = true;
        _description.SetLocalized("Выбери светлый квартал");
    }

    private static Texture2D CreateTexture(Color32[] pixels, Vector2Int size) {
        Texture2D texture = new(size.x, size.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void DestroyMaps() {
        foreach (Texture2D texture in _networkMaps.Values.Append(_plainMap).Where(t => t != null)) {
            Destroy(texture);
        }

        _networkMaps.Clear();
    }

    private void ShowNetworks(bool hasNetworks) {
        _hasNetworks = hasNetworks;
        _map.texture = hasNetworks ? GetNetworkMap(_network) : _plainMap;
        _legend.SetActive(hasNetworks);
        foreach ((NetworkKind kind, CanvasGroup row) in _legendRows) {
            row.alpha = kind == _network ? 1f : FaintRow;
        }
    }

    private Texture2D GetNetworkMap(NetworkKind kind) {
        if (!_networkMaps.TryGetValue(kind, out Texture2D map)) {
            _networkMaps[kind] = map = CreateTexture(_painter.PaintUtilities(_basePixels, kind), _painter.Size);
        }

        return map;
    }

    private void SelectNetwork(NetworkKind kind) {
        if (!_isLoading && _plainMap != null) {
            _network = kind;
            ShowNetworks(true);
        }
    }

    // Кнопка такая же, как внизу экрана, но в углу карты, под ней список сетей: ярко видна та, которую выбрали
    private void CreateNetworksButton() {
        RectTransform viewport = (RectTransform)_map.transform.parent;
        Button button = Instantiate(_closeButton, viewport);
        button.name = "Networks Button";
        button.GetComponentInChildren<TextMeshProUGUI>().SetLocalized("сети");
        button.onClick.AddListener(() => {
            if (!_isLoading && _plainMap != null) {
                ShowNetworks(!_hasNetworks);
            }
        });
        RectTransform place = (RectTransform)button.transform;
        PlaceInCorner(place, Vector2.one * LegendGap, place.sizeDelta);
        CreateLegend(viewport, new Vector2(LegendGap, LegendGap * 2f + place.sizeDelta.y), place.sizeDelta.x);
    }

    private void CreateLegend(RectTransform parent, Vector2 offset, float width) {
        List<(NetworkKind kind, Color32 color)> rows = CityMapPainter.Networks.Append((NetworkKind.HighVoltage, CityMapPainter.PowerLine)).ToList();
        Image back = CreateImage("Legend", parent, new Color(0.07f, 0.09f, 0.08f, 0.85f));
        PlaceInCorner(back.rectTransform, offset, new Vector2(width, rows.Count * LegendRow + LegendGap));
        _legend = back.gameObject;
        for (int i = 0; i < rows.Count; i++) {
            NetworkKind kind = rows[i].kind;
            Image row = CreateImage("Row", back.transform, Color.clear);
            row.raycastTarget = true;
            row.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectNetwork(kind));
            _legendRows[kind] = row.gameObject.AddComponent<CanvasGroup>();
            PlaceInCorner(row.rectTransform, new Vector2(0f, LegendGap / 2f + i * LegendRow), new Vector2(width, LegendRow));
            PlaceInCorner(CreateImage("Swatch", row.transform, rows[i].color).rectTransform, new Vector2(LegendGap, (LegendRow - SwatchSize) / 2f), Vector2.one * SwatchSize);
            TextMeshProUGUI text = Instantiate(_description, row.transform);
            text.raycastTarget = false;
            text.SetLocalized(NetworkNames[kind]);
            PlaceInCorner(text.rectTransform, new Vector2(LegendGap * 2f + SwatchSize, 0f), new Vector2(width - LegendGap * 3f - SwatchSize, LegendRow));
        }

        _legend.SetActive(false);
    }

    private static Image CreateImage(string name, Transform parent, Color color) {
        Image image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // Отступ от левого верхнего угла вправо и вниз
    private static void PlaceInCorner(RectTransform rect, Vector2 offset, Vector2 size) {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(offset.x, -offset.y);
    }

    // Значки лежат на карте под рамками кварталов и растут вместе с ней
    private void AddFacilityMarks() {
        _facilityMarks.ForEach(Destroy);
        _facilityMarks.Clear();
        foreach (CityFacility facility in _city.Utilities.Facilities) {
            if (!_facilityIcons.TryGetValue(facility.Kind, out Sprite icon) || icon == null) {
                continue;
            }

            Image mark = CreateImage(facility.Kind.ToString(), _map.transform, Color.white);
            mark.sprite = icon;
            mark.SetNativeSize();
            mark.rectTransform.anchoredPosition = Vector2Int.RoundToInt(facility.Area.center / MetersPerPixel - _map.rectTransform.sizeDelta / 2f);
            mark.transform.SetAsFirstSibling();
            _facilityMarks.Add(mark.gameObject);
        }
    }

    private Color32[] DimClosedBlocks(Color32[] pixels, int width) {
        for (int i = 0; i < pixels.Length; i++) {
            CityBlock block = _city.GetBlock(new Vector2(i % width + 0.5f, i / width + 0.5f) * MetersPerPixel);
            if (block == null || !_open.Contains(block)) {
                Color32 color = pixels[i];
                pixels[i] = new Color32((byte)(color.r * ClosedBrightness), (byte)(color.g * ClosedBrightness), (byte)(color.b * ClosedBrightness), byte.MaxValue);
            }
        }

        return pixels;
    }

    public void OnPointerMove(PointerEventData eventData) {
        if (FindPoint(eventData) is { } point && _city.GetBlock(point) is { } block && _open.Contains(block)) {
            _hover.Show(_city, block, _map.rectTransform.sizeDelta);
        } else {
            _hover.Hide();
        }
    }

    public void OnPointerClick(PointerEventData eventData) {
        if (eventData.dragging || FindPoint(eventData) is not { } point) {
            return;
        }

        if (_city.GetBlock(point) is { } block && _open.Contains(block)) {
            if (_isShared) {
                NetworkDataHolder.Instance.SelectBlockServerRpc(_seed, GetNumber(block));
            } else {
                Select(block);
            }
        } else if (_city.Utilities.Facilities.Find(f => f.Area.Contains(Vector2Int.FloorToInt(point))) is { } facility) {
            if (!_isShared) {
                Select(null);
            }

            _description.SetLocalized(facility.Name);
        }
    }

    // Только целые масштабы, чтобы пиксели карты остались квадратными. Точка под курсором остаётся под ним
    public void OnScroll(PointerEventData eventData) {
        RectTransform map = _map.rectTransform;
        float zoom = Mathf.Clamp(map.localScale.x + Mathf.Sign(eventData.scrollDelta.y), 1f, MaxZoom);
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)map.parent, eventData.position, eventData.enterEventCamera, out Vector2 pointer);
        map.anchoredPosition = pointer + (map.anchoredPosition - pointer) * (zoom / map.localScale.x);
        map.localScale = new Vector3(zoom, zoom, 1f);
    }

    private static int GetNumber(CityBlock block) => CityPiece.GetNumber(PieceKind.Block, block.Id);

    // Место города под курсором
    private Vector2? FindPoint(PointerEventData eventData) {
        if (_isLoading || _city == null || !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_map.transform.parent, eventData.position, eventData.enterEventCamera)) {
            return null;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(_map.rectTransform, eventData.position, eventData.enterEventCamera, out Vector2 point);
        return (point + _map.rectTransform.sizeDelta / 2f) * MetersPerPixel;
    }

    private void Select(CityBlock block) {
        _selected = block;
        _enterButton.interactable = block != null;
        if (block == null) {
            _selection.Hide();
            return;
        }

        // Пока игрок читает описание, квартал уже считается
        DistrictStorage.Prepare(_seed, new[] { GetNumber(block) });
        _selection.Show(_city, block, _map.rectTransform.sizeDelta);
        List<CityBuilding> apartments = block.Buildings.Where(CityCells.IsApartments).ToList();
        string district = apartments.Count == 0 ? "Частный сектор" : apartments.Count(CityCells.IsLowRise) * 2 > apartments.Count ? "Малоэтажки" : "Многоэтажки";
        foreach (string name in block.Buildings.Where(CityCells.IsPublic).Select(b => b.Name)) {
            district += $", {name.ToLower()}";
        }

        string street = block.Streets.Where(s => s.Name != null).OrderByDescending(s => s.Width).Select(s => s.Name).FirstOrDefault();
        int houses = apartments.Count + block.Buildings.Count(b => b.Kind == BuildingKind.PrivateHouse);
        _description.text = street == null ? $"{district}, домов: {houses}" : $"{district}, ул. {street}, домов: {houses}";
    }

    private void Enter() {
        if (_selected == null) {
            return;
        }

        if (_isShared) {
            Shared.IsEntering.Value = true;
            MenuEntryPoint.Instance.PlayOnline(_seed, new[] { GetNumber(_selected) }).Forget();
        } else {
            MenuEntryPoint.Instance.PlayBlocks(_seed, new[] { GetNumber(_selected) });
        }
    }

    private void OnDestroy() {
        DestroyMaps();
    }
}
