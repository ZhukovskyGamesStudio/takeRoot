using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingPanelGridView : MonoBehaviour {
    [SerializeField]
    private TextMeshProUGUI _name, _selectedNameText;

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

    private string _id;
    
    [SerializeField]

    private BuildingRecipeConfig _config;
    private Action<BuildingRecipeConfig> _openPanel;

    public void Init(Action<BuildingRecipeConfig> openPanel, ToggleGroup toggleGroup) {
        _openPanel = openPanel;
        _toggle.group = toggleGroup;
    }

    public void SetData(BuildingRecipeConfig config, bool isLocked, bool isNew) {
        _config = config;
        _name.SetLocalized(config.mainInfo.Name);
        _selectedNameText.SetLocalized(config.mainInfo.Name);
        _icon.sprite = _config.mainInfo.Icon;
        _icon.material = isLocked ? _silhouetteMaterial : null;
        _icon.color = isLocked ? _silhouetteColor : Color.white;
        _lockedOverlay.SetActive(isLocked);
        _newBadge.SetActive(isNew);
        _toggle.isOn = false;
    }

    public void Open(bool isOn) {
        if (!isOn) {
            return;
        }

        _newBadge.SetActive(false);
        _openPanel?.Invoke(_config);
    }
}