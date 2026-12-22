using System.Collections.Generic;
using UnityEngine;

public class NotificationsView : MonoBehaviour {
    [SerializeField]
    private NotificationLine _linePrefab;

    [SerializeField]
    private Transform _linesContainer;

    private Dictionary<NotificationData, NotificationLine> _lines = new Dictionary<NotificationData, NotificationLine>();

    public void Init() {
        ClearLines();
    }

    public void AddLine(NotificationData data) {
        var line = Instantiate(_linePrefab, _linesContainer);
        line.SetData(data, RemoveLine);
        _lines.Add(data, line);

        // Предупреждения всегда над обычными событиями
        if (!data.IsDeletable) {
            line.transform.SetAsFirstSibling();
        }
    }

    public void UpdateLine(NotificationData data) {
        if (_lines.TryGetValue(data, out NotificationLine line)) {
            line.SetData(data, RemoveLine);
        }
    }

    private void ClearLines() {
        foreach (Transform child in _linesContainer) {
            Destroy(child.gameObject);
        }
    }

    public void RemoveLine(NotificationData data) {
        if (_lines.Remove(data, out var line)) {
            Destroy(line.gameObject);
        }
    }
}