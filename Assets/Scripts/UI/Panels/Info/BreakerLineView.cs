using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BreakerLineView : MonoBehaviour {
    [SerializeField]
    private Button _button;

    [SerializeField]
    private Image _icon;

    [SerializeField]
    private Sprite _onIcon, _offIcon;

    [SerializeField]
    private TextMeshProUGUI _name, _state;

    [SerializeField]
    private Color _liveColor, _deadColor, _orderedColor;

    private string _stateKey;

    public void Init(string nameKey, int number, Action onClick) {
        _name.SetLocalized(nameKey, number);
        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() => onClick());
    }

    public void UpdateState(IHouseSwitch target, bool isOrdered) {
        _icon.sprite = target.IsOn ? _onIcon : _offIcon;
        _state.color = isOrdered ? _orderedColor : target.IsLive ? _liveColor : _deadColor;
        string key = isOrdered ? "ждёт поселенца" : target.StateKey;
        if (key != _stateKey) {
            _stateKey = key;
            _state.SetLocalized(key);
        }
    }
}
