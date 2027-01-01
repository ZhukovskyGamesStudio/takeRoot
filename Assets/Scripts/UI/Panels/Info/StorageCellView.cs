using System;
using Survival;
using UnityEngine;
using UnityEngine.UI;

// Один вид ресурса: хранят его в этом ящике или нет
public class StorageCellView : MonoBehaviour {
    [SerializeField]
    private Button _button;

    [SerializeField]
    private Image _back, _icon;

    [SerializeField]
    private HintTarget _hint;

    [SerializeField]
    private Color _allowedColor, _forbiddenColor, _forbiddenIconColor;

    private Action _onClick;

    private void Awake() {
        _button.onClick.AddListener(() => _onClick());
    }

    public void SetData(Sprite icon, string nameKey, bool isAllowed, Action onClick) {
        _onClick = onClick;
        _icon.sprite = icon;
        _icon.color = isAllowed ? Color.white : _forbiddenIconColor;
        _back.color = isAllowed ? _allowedColor : _forbiddenColor;
        _hint.Set(nameKey);
    }
}
