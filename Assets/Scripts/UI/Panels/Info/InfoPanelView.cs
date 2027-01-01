using System;
using UnityEngine;
using UnityEngine.UI;

public class InfoPanelView : MonoBehaviour {
    [SerializeField]
    private MainInfoPart _mainInfoPart;

    [SerializeField]
    private StorageInfoPart _storageInfoPart;

    [SerializeField]
    private StorageFilterPart _storageFilterPart;

    [SerializeField]
    private CraftingInfoPart _craftingInfoPart;
    
    [SerializeField]
    private ProgressInfoPart _progressInfoPart;

    [SerializeField]
    private FarmingInfoPart _farmingInfoPart;

    [SerializeField]
    private PanelInfoPart _panelInfoPart;

    [SerializeField]
    private Button _openResearchButton;

    [SerializeField]
    private Image _body;

    // На столько опускается одна шапка
    [SerializeField]
    private float _emptyShift = 390f;

    private InfoDataCombined _data;
    private Vector2? _place;

    public event Action OnOpenResearch;

    private void Awake() {
        _openResearchButton.onClick.AddListener(() => OnOpenResearch?.Invoke());
    }

    public void SetData(InfoDataCombined data) {
        _data = data;
        _openResearchButton.gameObject.SetActive(data.IsResearchStation);
        if (data.FarmingPlot != null) {
            _farmingInfoPart.SetData(data.FarmingPlot);
        } else {
            _farmingInfoPart.Disable();
        }

        if (data.Switches != null) {
            _panelInfoPart.SetData(data.Switches);
        } else {
            _panelInfoPart.Disable();
        }

        _mainInfoPart.SetData(data.MainInfoData, !data.IsBuilt);

        if (data.Blueprint != null) {
            _storageInfoPart.SetData(data.Blueprint);
        } else if (data.StorageData != null) {
            _storageInfoPart.SetData(data.StorageData);
        } else {
            _storageInfoPart.Disable();
        }

        if (data.SharedStorage != null) {
            _storageFilterPart.SetData(data.SharedStorage);
        } else {
            _storageFilterPart.Disable();
        }

        if (data.CraftingStation != null) {
            _craftingInfoPart.SetData(data.CraftingStation);
        } else {
            _craftingInfoPart.Disable();
        }

        // У грядки свои полоски роста и воды
        if (data.ProgressData != null && data.FarmingPlot == null) {
            _progressInfoPart.SetData(data.ProgressData);
        } else {
            _progressInfoPart.Disable();
        }

        ShowBody();
    }

    // Ход работы появляется и при открытой карточке
    private void Update() {
        if (_data != null) {
            ShowBody();
        }
    }

    private void ShowBody() {
        bool hasBody = _data.IsResearchStation || _data.FarmingPlot != null || _data.Switches != null || _data.Blueprint != null || _data.StorageData != null || _data.CraftingStation != null
            || _data.ProgressData is { InfoViewEnabled: true };
        RectTransform rect = (RectTransform)transform;
        _place ??= rect.anchoredPosition;
        _body.enabled = hasBody;
        rect.anchoredPosition = hasBody ? _place.Value : _place.Value + Vector2.down * _emptyShift;
    }
}
