using System;
using UnityEngine;
using UnityEngine.UI;

public class InfoPanelView : MonoBehaviour {
    [SerializeField]
    private MainInfoPart _mainInfoPart;

    [SerializeField]
    private StorageInfoPart _storageInfoPart;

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

    public event Action OnOpenResearch;

    private void Awake() {
        _openResearchButton.onClick.AddListener(() => OnOpenResearch?.Invoke());
    }

    public void SetData(InfoDataCombined data) {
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

        _mainInfoPart.SetData(data.MainInfoData);

        if (data.Blueprint != null) {
            _storageInfoPart.SetData(data.Blueprint);
        } else if (data.StorageData != null) {
            _storageInfoPart.SetData(data.StorageData);
        } else {
            _storageInfoPart.Disable();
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
    }
}