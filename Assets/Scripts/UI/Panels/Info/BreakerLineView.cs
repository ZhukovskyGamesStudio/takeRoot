using System;
using System.Collections.Generic;
using Survival;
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

    // Цена или топливо: значки под названием
    [SerializeField]
    private ImageTextPair _resourceSample;

    [SerializeField]
    private ResourcesTable _resourcesTable;

    [SerializeField]
    private float _height = 40f, _heightWithResources = 76f;

    private LineList<ImageTextPair> _resourceLines;
    private string _stateKey;

    public void Init(string nameKey, int number, Action onClick) {
        _name.SetLocalized(nameKey, number);
        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() => onClick());
    }

    public void UpdateState(IHouseSwitch target, bool isOrdered, IReadOnlyDictionary<ResourceType, int> stock) {
        ShowResources((target as IResourceSwitch)?.Resources ?? Array.Empty<ResourceData>(), stock);
        _icon.sprite = target.IsOn ? _onIcon : _offIcon;
        _state.color = isOrdered ? _orderedColor : target.IsLive ? _liveColor : _deadColor;
        string key = isOrdered ? "ждёт поселенца" : target.StateKey;
        if (key != _stateKey) {
            _stateKey = key;
            _state.SetLocalized(key);
        }
    }

    private void ShowResources(IReadOnlyList<ResourceData> resources, IReadOnlyDictionary<ResourceType, int> stock) {
        _resourceLines ??= new LineList<ImageTextPair>(_resourceSample);
        _resourceLines.Show(resources, (view, data) => {
            view.SetData(_resourcesTable.ResourceIconsDictionary[data.ResourceType], data.Amount > 0 ? data.Amount.ToString() : string.Empty);
            view.SetTextColor(stock.GetValueOrDefault(data.ResourceType) < data.Amount ? _deadColor : _liveColor);
        });
        ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, resources.Count > 0 ? _heightWithResources : _height);
    }
}
