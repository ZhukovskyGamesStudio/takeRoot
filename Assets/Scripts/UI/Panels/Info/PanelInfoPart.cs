using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;

// Автоматы или краны: какие включены, доходит ли до них ток или вода и к каким уже идёт поселенец
public class PanelInfoPart : MonoBehaviour {
    [SerializeField]
    private BreakerLineView _linePrefab;

    [SerializeField]
    private Transform _linesContainer;

    private readonly List<BreakerLineView> _lines = new();
    private IHouseSwitchService _service;
    private IReadOnlyList<IHouseSwitch> _switches;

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
                _lines[i].Init(target.NameKey, () => _service.Order(target));
            }
        }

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
        for (int i = 0; i < _switches.Count; i++) {
            _lines[i].UpdateState(_switches[i], _service.IsOrdered(_switches[i]));
        }
    }
}
