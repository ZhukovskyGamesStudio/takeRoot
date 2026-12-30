using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingPanelGridView : MonoBehaviour {
    [SerializeField]
    private TextMeshProUGUI _name, _selectedNameText;

    // Подложка под названием в две строки, обычная и у выбранной карточки
    [SerializeField]
    private GameObject _plate, _selectedPlate;

    [SerializeField]
    private Image _icon;

    [SerializeField]
    private Toggle _toggle;

    [Header("Locked by research"), SerializeField]
    private GameObject _lockedOverlay;

    [SerializeField]
    private Material _silhouetteMaterial;

    [SerializeField]
    private Color _silhouetteColor;

    [SerializeField]
    private GameObject _newBadge;

    // Кегль, с которым ещё помещаются две строки
    private const float TwoLinesSize = 13f;
    private const float LargestSize = 16f, SmallestSize = 9f, LineHeight = 16f, TwoLinesHeight = 30f, IconShift = 8f;
    private Vector2 _iconPosition, _iconSize;

    private string _id;
    
    [SerializeField]

    private BuildingRecipeConfig _config;
    private Action<BuildingRecipeConfig> _openPanel;

    public void Init(Action<BuildingRecipeConfig> openPanel, ToggleGroup toggleGroup) {
        _openPanel = openPanel;
        _toggle.group = toggleGroup;
        _iconPosition = _icon.rectTransform.anchoredPosition;
        _iconSize = _icon.rectTransform.sizeDelta;
    }

    public void SetData(BuildingRecipeConfig config, bool isLocked, bool isNew) {
        _config = config;
        _name.SetLocalized(config.mainInfo.Name);
        _selectedNameText.SetLocalized(config.mainInfo.Name);
        FitName();
        _icon.sprite = _config.mainInfo.Icon;
        _icon.material = isLocked ? _silhouetteMaterial : null;
        _icon.color = isLocked ? _silhouetteColor : Color.white;
        _lockedOverlay.SetActive(isLocked);
        _newBadge.SetActive(isNew);
        _toggle.isOn = false;
    }

    // Длинное название в одну строку сжималось до нечитаемого: даём ему вторую, а рисунку чуть меньше места
    private void FitName() {
        float width = _name.rectTransform.rect.width;
        _name.fontSize = LargestSize;
        bool isLong = GetWidth(_name.text) > width && _name.text.Contains(' ');
        // Слово не переносится по буквам, поэтому размер даёт самое длинное
        float size = Mathf.Clamp(LargestSize * width / _name.text.Split(' ').Max(GetWidth), SmallestSize, isLong ? TwoLinesSize : LargestSize);
        _plate.SetActive(isLong);
        _selectedPlate.SetActive(isLong);
        foreach (TextMeshProUGUI text in new[] { _name, _selectedNameText }) {
            text.fontSize = Mathf.Floor(size);
            text.rectTransform.sizeDelta = new Vector2(text.rectTransform.sizeDelta.x, isLong ? TwoLinesHeight : LineHeight);
        }

        _icon.rectTransform.anchoredPosition = _iconPosition + Vector2.up * (isLong ? IconShift : 0f);
        _icon.rectTransform.sizeDelta = _iconSize - Vector2.up * (isLong ? IconShift * 2f : 0f);
    }

    private float GetWidth(string text) => _name.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity).x;

    public void Open(bool isOn) {
        if (!isOn) {
            return;
        }

        _newBadge.SetActive(false);
        _openPanel?.Invoke(_config);
    }
}