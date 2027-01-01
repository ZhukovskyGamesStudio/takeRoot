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

// Карта города в меню: по ней выбирают клетку, в которую войти
public class CityMapPanel : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IScrollHandler {
    private const int MetersPerPixel = 5;
    private const int CellPixels = CityCells.Size / MetersPerPixel;
    private const float MaxZoom = 3f;

    // Куда войти пока нельзя, то темнее
    private const float ClosedBrightness = 0.55f;
    private const float OpenBorderBrightness = 0.86f;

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
    private Dictionary<Vector2Int, int> _openCells;
    private Vector2Int? _selected;
    private int _seed;
    private bool _isLoading;

    // Карта открыта вдвоём: город и клетка общие, входит хост
    private bool _isShared, _hasShownEntering;
    private TextMeshProUGUI _hostDecides;

    private static SelectRaceNetworkData Shared => NetworkDataHolder.Instance.SelectRaceData;
    private static bool IsHost => NetworkManager.Singleton.IsHost;

    private void Awake() {
        _enterButton.onClick.AddListener(Enter);
        _newCityButton.onClick.AddListener(CreateNewCity);
        _closeButton.onClick.AddListener(Close);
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

        Vector2Int? cell = Shared.Cell.Value == SelectRaceNetworkData.NoCell ? null : Shared.Cell.Value;
        if (_selected != cell) {
            Select(cell);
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
        _hoverFrame.gameObject.SetActive(false);
        _newCityButton.interactable = false;
        _description.SetLocalized("Собираю город...");
        try {
            _city = await CityStorage.GetAsync(seed);
            _openCells = CityCells.FindOpen(_city);
            CityMapPainter painter = new(_city, MetersPerPixel);
            (Color32[] map, Color32[] plain) = await Task.Run(() => {
                Color32[] pixels = DimClosedCells(painter.Paint(), painter.Size.x);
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
        _description.SetLocalized("Выбери светлую клетку");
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

    // Значки лежат на карте под рамками клеток и растут вместе с ней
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

    private Color32[] DimClosedCells(Color32[] pixels, int width) {
        for (int i = 0; i < pixels.Length; i++) {
            int x = i % width, y = i / width;
            bool isOpen = _openCells.ContainsKey(new Vector2Int(x / CellPixels, y / CellPixels));
            bool isBorder = x % CellPixels == 0 || y % CellPixels == 0;
            float brightness = !isOpen ? ClosedBrightness : isBorder ? OpenBorderBrightness : 1f;
            Color32 color = pixels[i];
            pixels[i] = new Color32((byte)(color.r * brightness), (byte)(color.g * brightness), (byte)(color.b * brightness), byte.MaxValue);
        }

        return pixels;
    }

    public void OnPointerMove(PointerEventData eventData) {
        Vector2Int? cell = FindOpenCell(eventData);
        _hoverFrame.gameObject.SetActive(cell.HasValue);
        if (cell.HasValue) {
            PlaceFrame(_hoverFrame, cell.Value);
        }
    }

    public void OnPointerClick(PointerEventData eventData) {
        if (eventData.dragging || FindCell(eventData) is not { } cell) {
            return;
        }

        if (_openCells.ContainsKey(cell)) {
            if (_isShared) {
                NetworkDataHolder.Instance.SelectCellServerRpc(_seed, cell);
            } else {
                Select(cell);
            }
        } else if (_city.Utilities.Facilities.Find(f => CityCells.GetCell(f.Area.center) == cell) is { } facility) {
            if (!_isShared) {
                Select(null);
            }

            _description.text = Localization.Get(facility.Name);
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

    private Vector2Int? FindOpenCell(PointerEventData eventData) => FindCell(eventData) is { } cell && _openCells.ContainsKey(cell) ? cell : null;

    private Vector2Int? FindCell(PointerEventData eventData) {
        if (_isLoading || _city == null || !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_map.transform.parent, eventData.position, eventData.enterEventCamera)) {
            return null;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(_map.rectTransform, eventData.position, eventData.enterEventCamera, out Vector2 point);
        return CityCells.GetCell((point + _map.rectTransform.sizeDelta / 2f) * MetersPerPixel);
    }

    private void Select(Vector2Int? cell) {
        _selected = cell;
        _selectedFrame.gameObject.SetActive(cell.HasValue);
        _enterButton.interactable = cell.HasValue;
        if (!cell.HasValue) {
            return;
        }

        // Пока игрок читает описание, клетка уже считается
        DistrictStorage.Prepare(_seed, cell.Value);
        PlaceFrame(_selectedFrame, cell.Value);
        string street = CityCells.GetStreetName(_city, cell.Value);
        List<CityBuilding> apartments = _city.Buildings.Where(b => CityCells.IsApartments(b) && CityCells.GetApartments(b, cell.Value).HasValue).ToList();
        string district = apartments.Count == 0 ? "Частный сектор" : apartments.Count(CityCells.IsLowRise) * 2 > apartments.Count ? "Малоэтажки" : "Пятиэтажки";
        foreach (string name in _city.Buildings.Where(b => CityCells.IsPublic(b) && CityCells.GetCell(b.Area.center) == cell.Value).Select(b => b.Name)) {
            district += $", {name.ToLower()}";
        }

        _description.text = street == null ? $"{district}, домов: {_openCells[cell.Value]}" : $"{district}, ул. {street}, домов: {_openCells[cell.Value]}";
    }

    private void PlaceFrame(RectTransform frame, Vector2Int cell) {
        frame.sizeDelta = Vector2.one * CellPixels;
        frame.anchoredPosition = ((Vector2)cell + Vector2.one / 2f) * CellPixels - _map.rectTransform.sizeDelta / 2f;
    }

    private void Enter() {
        if (!_selected.HasValue) {
            return;
        }

        if (_isShared) {
            Shared.IsEntering.Value = true;
            MenuEntryPoint.Instance.PlayOnline(_seed, _selected.Value).Forget();
        } else {
            MenuEntryPoint.Instance.PlayCell(_seed, _selected.Value);
        }
    }

    private void OnDestroy() {
        DestroyMaps();
    }
}
