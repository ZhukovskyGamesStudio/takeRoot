using System;
using TMPro;
using Survival;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class NotificationLine : MonoBehaviour, IPointerClickHandler {
    [field: SerializeField]
    public AYellowpaper.SerializedCollections.SerializedDictionary<NotificationType, Color> Colors { get; private set; }

    [SerializeField]
    private TextMeshProUGUI _text;

    [SerializeField]
    private Button _deleteButton;

    [SerializeField]
    private GameObject _questionIcon;

    [SerializeField]
    private HintTarget _hint;

    private Action<Vector2> _onFocus;
    private Action<NotificationData> _onDelete;
    private NotificationData _data;

    public void SetData(NotificationData data, Action<NotificationData> onDelete, Action<Vector2> onFocus, Phrase hidden = null) {
        _data = data;
        _onDelete = onDelete;
        _onFocus = onFocus;
        _text.SetLocalized(data.Count > 1 ? Phrase.Of("{0} (x{1})", data.Message, data.Count) : data.Message);
        _hint.Set(hidden);
        SetNotificationColor(data);
        _deleteButton.gameObject.SetActive(data.IsDeletable);
        _questionIcon.SetActive(data.Type == NotificationType.Question);
    }

    private void SetNotificationColor(NotificationData data) {
        try {
            _text.color = Colors[data.Type];
        } catch (Exception e) {
            Debug.LogError($"NotificationLine: Color for NotificationType {data.Type} not found. Exception: {e.Message}");
            _text.color = Color.white; // Fallback color
        }
    }

    // Клик по надписи показывает, где это случилось, а вопрос открывает
    public void OnPointerClick(PointerEventData eventData) {
        if (_data.OnClick != null) {
            _data.OnClick();
        } else if (_data.Position is { } position) {
            _onFocus?.Invoke(position);
        }
    }

    public void Delete() {
        _onDelete?.Invoke(_data);
    }
}