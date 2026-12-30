using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class NotificationsView : MonoBehaviour {
    // Событий на экране не больше стольких, старые уходят сами
    private const int MaxEvents = 5;
    private const float EventSeconds = 45f, CheckInterval = 1f;

    [SerializeField]
    private NotificationLine _linePrefab;

    [SerializeField]
    private Transform _linesContainer;

    private readonly Dictionary<NotificationData, NotificationLine> _lines = new();

    // События по порядку, у каждого время последнего повтора
    private readonly List<(NotificationData Data, float Time)> _events = new();
    private Action<Vector2> _onFocus;
    private float _nextCheckTime;

    public void Init(Action<Vector2> onFocus) {
        _onFocus = onFocus;
        ClearLines();
    }

    public void AddLine(NotificationData data) {
        if (data.IsDeletable && TryStack(data)) {
            return;
        }

        NotificationLine line = Instantiate(_linePrefab, _linesContainer);
        line.SetData(data, RemoveLine, _onFocus);
        _lines.Add(data, line);

        // Предупреждения всегда над обычными событиями
        if (!data.IsDeletable) {
            line.transform.SetAsFirstSibling();
            return;
        }

        _events.Add((data, Time.unscaledTime));
        if (_events.Count > MaxEvents) {
            RemoveLine(_events[0].Data);
        }
    }

    public void UpdateLine(NotificationData data) {
        if (_lines.TryGetValue(data, out NotificationLine line)) {
            line.SetData(data, RemoveLine, _onFocus);
        }
    }

    public void RemoveLine(NotificationData data) {
        _events.RemoveAll(e => e.Data == data);
        if (_lines.Remove(data, out var line)) {
            Destroy(line.gameObject);
        }
    }

    // То же самое ещё раз — счётчик в прежней строке, а место свежее
    private bool TryStack(NotificationData data) {
        int index = _events.FindIndex(e => e.Data.Type == data.Type && e.Data.Message == data.Message);
        if (index < 0) {
            return false;
        }

        NotificationData shown = _events[index].Data;
        shown.Count++;
        shown.Position = data.Position ?? shown.Position;
        _events.RemoveAt(index);
        _events.Add((shown, Time.unscaledTime));
        _lines[shown].transform.SetAsLastSibling();
        UpdateLine(shown);
        return true;
    }

    // Тревога висит, пока её не закроют
    private void Update() {
        if (Time.unscaledTime < _nextCheckTime) {
            return;
        }

        _nextCheckTime = Time.unscaledTime + CheckInterval;
        foreach ((NotificationData data, float _) in _events.Where(e => e.Data.Type != NotificationType.Alarm && Time.unscaledTime - e.Time > EventSeconds).ToList()) {
            RemoveLine(data);
        }
    }

    private void ClearLines() {
        foreach (Transform child in _linesContainer) {
            Destroy(child.gameObject);
        }
    }
}
