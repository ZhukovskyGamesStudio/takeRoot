using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public class StorageInfoPart : MonoBehaviour {
    [SerializeField]
    private ImageTextPair _storageSpacePrefab;

    [SerializeField]
    private Transform _storageSpacesContainer;

    [SerializeField]
    private ResourcesTable _resourcesTable;

    [SerializeField]
    private TextMeshProUGUI _titleText;

    private readonly List<ImageTextPair> _lines = new();
    private StorageData _data;
    private BuildingBlueprint _blueprint;

    public void SetData(StorageData data) {
        _data = data;
        _blueprint = null;
        CreateLines("хранилище", data.Resources.Count);
        UpdateLines();
    }

    // Чертёж: сколько материалов уже принесли из нужного количества
    public void SetData(BuildingBlueprint blueprint) {
        _data = null;
        _blueprint = blueprint;
        CreateLines("материалы:", blueprint.RequiredResources.Count);
        UpdateBlueprintLines();
    }

    private void CreateLines(string title, int amount) {
        gameObject.SetActive(true);
        _titleText.SetLocalized(title);
        foreach (Transform child in _storageSpacesContainer) {
            Destroy(child.gameObject);
        }

        _lines.Clear();

        for (int i = 0; i < amount; i++) {
            _lines.Add(Instantiate(_storageSpacePrefab, _storageSpacesContainer));
        }
    }

    // Содержимое меняется, пока панель открыта
    private void Update() {
        if (_data != null) {
            UpdateLines();
        }

        if (_blueprint != null) {
            UpdateBlueprintLines();
        }
    }

    private void UpdateBlueprintLines() {
        for (int i = 0; i < _lines.Count; i++) {
            (ResourceType type, int required) = _blueprint.RequiredResources.ElementAt(i);
            _lines[i].SetData(_resourcesTable.ResourceIconsDictionary[type], $"{_blueprint.ResourceStorage[type]}/{required}");
        }
    }

    private void UpdateLines() {
        for (int i = 0; i < _lines.Count; i++) {
            ResourceData resourceData = _data.Resources[i];
            string amountText = resourceData.Amount > 0 ? resourceData.Amount.ToString() : "";
            _lines[i].SetData(_resourcesTable.ResourceIconsDictionary[resourceData.ResourceType], amountText);
        }
    }

    public void Disable() {
        gameObject.SetActive(false);
    }
}