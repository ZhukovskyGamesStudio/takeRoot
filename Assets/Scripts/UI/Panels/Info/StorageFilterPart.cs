using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using GameResources;
using Survival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Что хранят в ящике и насколько он важен. Ящик общий: второй игрок мог поменять настройки, пока окно открыто
public class StorageFilterPart : MonoBehaviour {
    [SerializeField]
    private Button[] _priorityButtons;

    [SerializeField]
    private Color _filledColor, _emptyColor;

    [SerializeField]
    private TextMeshProUGUI _priorityName;

    [SerializeField]
    private Button _allButton, _noneButton, _copyButton, _pasteButton;

    // Пока ничего не скопировано, кнопка бледная
    [SerializeField]
    private CanvasGroup _pasteGroup;

    [SerializeField]
    private StorageGroupView _groupSample;

    [SerializeField]
    private ResourcesTable _resourcesTable;

    private IStorageService _service;
    private LineList<StorageGroupView> _groups;
    private ResourceType[] _types;
    private Storage _storage;
    private List<ResourceGroup> _shownGroups;
    private ResourceSet _shownForbidden;
    private StoragePriority _shownPriority;
    private (ResourceSet Allowed, StoragePriority Priority)? _copied;

    public void SetData(Storage storage) {
        Init();
        _storage = storage;
        _shownGroups = ResourceGroup.Split(_types.Where(storage.CanHold).ToList());
        gameObject.SetActive(true);
        Refresh();
    }

    public void Disable() {
        _storage = null;
        gameObject.SetActive(false);
    }

    private void Init() {
        if (_service != null) {
            return;
        }

        _service = ServiceLocator.Container.Single<IStorageService>();
        _groups = new LineList<StorageGroupView>(_groupSample);
        _types = ServiceLocator.Container.Single<IConfigsProvider>().Get<ResourcesConfig>().ResourcesPrefabs.Select(r => r.Type).Distinct().ToArray();
        for (int i = 0; i < _priorityButtons.Length; i++) {
            StoragePriority priority = (StoragePriority)i;
            _priorityButtons[i].onClick.AddListener(() => _service.SetPriority(_storage, priority));
        }

        _allButton.onClick.AddListener(() => _service.SetAllowed(_storage, ResourceSet.All, true));
        _noneButton.onClick.AddListener(() => _service.SetAllowed(_storage, ResourceSet.All, false));
        _copyButton.onClick.AddListener(Copy);
        _pasteButton.onClick.AddListener(Paste);
    }

    private void Update() {
        if (_storage != null && (!_shownForbidden.Equals(_storage.Forbidden) || _shownPriority != _storage.Priority)) {
            Refresh();
        }
    }

    private void Refresh() {
        _shownForbidden = _storage.Forbidden;
        _shownPriority = _storage.Priority;
        for (int i = 0; i < _priorityButtons.Length; i++) {
            _priorityButtons[i].image.color = i <= (int)_shownPriority ? _filledColor : _emptyColor;
        }

        _priorityName.SetLocalized(GetNameKey(_shownPriority));
        ResourceSet allowed = ResourceSet.All.Without(_shownForbidden);
        _groups.Show(_shownGroups, (view, group) => view.SetData(group, allowed, _resourcesTable, (types, isAllowed) => _service.SetAllowed(_storage, types, isAllowed)));
    }

    // Витрина берёт одни артефакты, и скопированный с неё ящик тоже будет только под них
    private void Copy() {
        _copied = (ResourceSet.Of(_types.Where(_storage.Accepts)), _storage.Priority);
        _pasteGroup.interactable = true;
        _pasteGroup.alpha = 1f;
    }

    private void Paste() {
        if (_copied is not { } copied) {
            return;
        }

        _service.SetAllowed(_storage, ResourceSet.All.Without(copied.Allowed), false);
        _service.SetAllowed(_storage, copied.Allowed, true);
        _service.SetPriority(_storage, copied.Priority);
    }

    private static string GetNameKey(StoragePriority priority) {
        return priority switch {
            StoragePriority.Low => "низкий",
            StoragePriority.Normal => "обычный",
            StoragePriority.Raised => "повышенный",
            StoragePriority.High => "высокий",
            _ => "наивысший"
        };
    }
}
