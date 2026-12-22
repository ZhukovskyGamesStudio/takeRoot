using System.Collections.Generic;
using UnityEngine;

public class StorageInfoPart : MonoBehaviour {
    [SerializeField]
    private ImageTextPair _storageSpacePrefab;

    [SerializeField]
    private Transform _storageSpacesContainer;

    [SerializeField]
    private ResourcesTable _resourcesTable;

    private readonly List<ImageTextPair> _lines = new();
    private StorageData _data;

    public void SetData(StorageData data) {
        gameObject.SetActive(true);
        _data = data;

        foreach (Transform child in _storageSpacesContainer) {
            Destroy(child.gameObject);
        }

        _lines.Clear();

        foreach (ResourceData _ in data.Resources) {
            _lines.Add(Instantiate(_storageSpacePrefab, _storageSpacesContainer));
        }

        UpdateLines();
    }

    // Содержимое меняется, пока панель открыта
    private void Update() {
        if (_data != null) {
            UpdateLines();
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