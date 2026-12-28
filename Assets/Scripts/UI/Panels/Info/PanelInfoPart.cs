using System.Collections.Generic;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

// Автоматы щитка: какие включены, куда идёт ток и к каким уже идёт поселенец
public class PanelInfoPart : MonoBehaviour {
    [SerializeField]
    private BreakerLineView _linePrefab;

    [SerializeField]
    private Transform _linesContainer;

    private readonly List<BreakerLineView> _lines = new();
    private IHousePowerService _power;
    private HousePower _house;

    public void SetData(HousePower house) {
        _power ??= ServiceLocator.Container.Single<IHousePowerService>();
        _house = house;
        gameObject.SetActive(true);
        while (_lines.Count < house.Breakers.Count) {
            _lines.Add(Instantiate(_linePrefab, _linesContainer));
        }

        for (int i = 0; i < _lines.Count; i++) {
            _lines[i].gameObject.SetActive(i < house.Breakers.Count);
            if (i < house.Breakers.Count) {
                Circuits breaker = house.Breakers[i];
                _lines[i].Init(GetNameKey(breaker), () => _power.Order(house, breaker));
            }
        }

        UpdateData();
    }

    public void Disable() {
        _house = null;
        gameObject.SetActive(false);
    }

    // Поселенец доходит до щитка, пока панель открыта
    private void Update() {
        if (_house != null) {
            UpdateData();
        }
    }

    private void UpdateData() {
        for (int i = 0; i < _house.Breakers.Count; i++) {
            Circuits breaker = _house.Breakers[i];
            _lines[i].UpdateState(_house.IsOn(breaker), _house.IsLive(breaker), _power.IsOrdered(_house, breaker));
        }
    }

    private static string GetNameKey(Circuits breaker) {
        return breaker switch {
            Circuits.Main => "весь дом",
            Circuits.Lamps => "свет",
            Circuits.Sockets => "розетки",
            Circuits.Kitchen => "кухня и ванная",
            Circuits.Stove => "плита",
            _ => "второй этаж"
        };
    }
}
