using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingsPanelInfoPage : MonoBehaviour {
    [SerializeField]
    private TextMeshProUGUI _header, _description, _footprint, _hp;

    [SerializeField]
    private List<Image> _ingridientImages;

    [SerializeField]
    private List<TextMeshProUGUI> _ingridientCountTexts;

    [SerializeField]
    private ResourcesTable _resourcesTable;

    [SerializeField]
    private GameObject _notSelectedState, _selectedState, _lockedState;

    [SerializeField]
    private TextMeshProUGUI _lockedHeader, _lockedText;

    private static readonly Color Missing = new(0.71f, 0.2f, 0.15f);
    private Color? _countColor;

    public void SetEmptyData() {
        ShowState(_notSelectedState);
    }

    public void SetLockedData(BuildingRecipeConfig recipeConfig, string researchName) {
        ShowState(_lockedState);
        _lockedHeader.SetLocalized(recipeConfig.mainInfo.Name);
        _lockedText.SetLocalized("изучите технологию «{0}», чтобы открыть", researchName);
    }

    private void ShowState(GameObject state) {
        _notSelectedState.SetActive(state == _notSelectedState);
        _selectedState.SetActive(state == _selectedState);
        _lockedState.SetActive(state == _lockedState);
    }

    public void SetData(BuildingRecipeConfig recipeConfig, Dictionary<ResourceType, int> available) {
        ShowState(_selectedState);
        _header.SetLocalized(recipeConfig.mainInfo.Name);
        _description.SetLocalized(recipeConfig.mainInfo.Description);
        _footprint.text = $"{recipeConfig.Footprint.x}x{recipeConfig.Footprint.y}";
        _hp.text = $"{recipeConfig.Hp}";

        foreach (Image ingridient in _ingridientImages) {
            ingridient.gameObject.SetActive(false);
        }

        int shownIngridients = Mathf.Min(_ingridientImages.Count, recipeConfig.Ingridients.Count);
        for (int i = 0; i < shownIngridients; i++) {
            _ingridientImages[i].gameObject.SetActive(true);
            ResourceType type = recipeConfig.Ingridients.Keys.ElementAt(i);
            _ingridientImages[i].sprite = _resourcesTable.ResourceIconsDictionary[type];
            int needed = recipeConfig.Ingridients[type];
            _countColor ??= _ingridientCountTexts[i].color;
            // Чего не хватает, видно до постройки
            _ingridientCountTexts[i].text = needed.ToString();
            _ingridientCountTexts[i].color = available.GetValueOrDefault(type) < needed ? Missing : _countColor.Value;
        }
    }
}