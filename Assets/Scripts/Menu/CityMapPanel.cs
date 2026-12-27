using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LevelGeneration;
using TMPro;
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

    [SerializeField]
    private RawImage _map;

    [SerializeField]
    private RectTransform _hoverFrame, _selectedFrame;

    [SerializeField]
    private TextMeshProUGUI _description;

    [SerializeField]
    private Button _enterButton, _newCityButton, _closeButton;

    private CityPlan _city;
    private Dictionary<Vector2Int, int> _openCells;
    private Vector2Int? _selected;
    private int _seed;
    private bool _isLoading;

    private void Awake() {
        _enterButton.onClick.AddListener(Enter);
        _newCityButton.onClick.AddListener(CreateNewCity);
        _closeButton.onClick.AddListener(() => gameObject.SetActive(false));
    }

    public void Open() {
        gameObject.SetActive(true);
        if (_city == null) {
            Load(CityStorage.LoadSeed());
        }
    }

    private void CreateNewCity() {
        int seed = CityStorage.GetNewSeed();
        CityStorage.SaveSeed(seed);
        Load(seed);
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
            Color32[] pixels = await Task.Run(() => DimClosedCells(painter.Paint(), painter.Size.x));
            // Пока считали, из меню могли выйти
            if (this != null) {
                Show(pixels, painter.Size);
            }
        } catch (System.Exception e) {
            Debug.LogException(e);
        } finally {
            _isLoading = false;
        }
    }

    private void Show(Color32[] pixels, Vector2Int size) {
        Texture2D texture = new(size.x, size.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        if (_map.texture != null) {
            Destroy(_map.texture);
        }

        _map.texture = texture;
        _map.color = Color.white;
        _map.rectTransform.sizeDelta = size;
        _map.rectTransform.localScale = Vector3.one;
        _map.rectTransform.anchoredPosition = -(_city.Center / MetersPerPixel - (Vector2)size / 2f);
        _newCityButton.interactable = true;
        _description.SetLocalized("Выбери светлую клетку");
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
        if (!eventData.dragging && FindOpenCell(eventData) is { } cell) {
            Select(cell);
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

    private Vector2Int? FindOpenCell(PointerEventData eventData) {
        if (_isLoading || _city == null || !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_map.transform.parent, eventData.position, eventData.enterEventCamera)) {
            return null;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(_map.rectTransform, eventData.position, eventData.enterEventCamera, out Vector2 point);
        Vector2Int cell = CityCells.GetCell((point + _map.rectTransform.sizeDelta / 2f) * MetersPerPixel);
        return _openCells.ContainsKey(cell) ? cell : null;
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
        if (_selected.HasValue) {
            MenuEntryPoint.Instance.PlayCell(_seed, _selected.Value);
        }
    }

    private void OnDestroy() {
        if (_map.texture != null) {
            Destroy(_map.texture);
        }
    }
}
