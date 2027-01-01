using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;

// Автоматы или краны: какие включены, доходит ли до них ток или вода и к каким уже идёт поселенец
public class PanelInfoPart : MonoBehaviour {
    private const float StockInterval = 0.5f;

    [SerializeField]
    private BreakerLineView _linePrefab;

    [SerializeField]
    private RectTransform _linesContainer;

    private readonly List<BreakerLineView> _lines = new();
    private IHouseSwitchService _service;
    private IReadOnlyList<IHouseSwitch> _switches;
    private Dictionary<ResourceType, int> _stock;
    private float _nextStockTime;

    public void SetData(IReadOnlyList<IHouseSwitch> switches) {
        _service ??= ServiceLocator.Container.Single<IHouseSwitchService>();
        _switches = switches;
        gameObject.SetActive(true);
        while (_lines.Count < switches.Count) {
            _lines.Add(Instantiate(_linePrefab, _linesContainer));
        }

        for (int i = 0; i < _lines.Count; i++) {
            _lines[i].gameObject.SetActive(i < switches.Count);
            if (i < switches.Count) {
                IHouseSwitch target = switches[i];
                _lines[i].Init(target.NameKey, target.Number, () => _service.Order(target));
            }
        }

        // Список прошлого щита могли прокрутить
        _linesContainer.anchoredPosition = Vector2.zero;
        UpdateData();
    }

    public void Disable() {
        _switches = null;
        gameObject.SetActive(false);
    }

    // Поселенец доходит до щитка или крана, пока панель открыта
    private void Update() {
        if (_switches != null) {
            UpdateData();
        }
    }

    private void UpdateData() {
        if (Time.unscaledTime >= _nextStockTime) {
            _nextStockTime = Time.unscaledTime + StockInterval;
            _stock = ServiceLocator.Container.Single<IResourceManager>().TotalResources();
        }

        for (int i = 0; i < _switches.Count; i++) {
            _lines[i].UpdateState(_switches[i], _service.IsOrdered(_switches[i]), _stock);
        }
    }
}
