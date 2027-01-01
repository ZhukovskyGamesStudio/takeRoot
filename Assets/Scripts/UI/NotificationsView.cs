using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class NotificationsView : MonoBehaviour {
    // Событий на экране не больше стольких, старые уходят сами
    private const int MaxEvents = 4;

    // Больше не помещается под целями, остальное сворачивается в «ещё N»
    private const int MaxLines = 6;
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
    private NotificationLine _moreLine;

    public void Init(Action<Vector2> onFocus) {
        _onFocus = onFocus;
        ClearLines();
        _moreLine = Instantiate(_linePrefab, _linesContainer);
        _moreLine.gameObject.SetActive(false);
    }

    public void AddLine(NotificationData data) {
        if (data.IsDeletable && TryStack(data)) {
            return;
        }

        NotificationLine line = Instantiate(_linePrefab, _linesContainer);
        line.SetData(data, RemoveLine, _onFocus);
        _lines.Add(data, line);

        // Сверху тревоги, под ними предупреждения, ниже обычные события
        if (!data.IsDeletable || data.Type == NotificationType.Alarm) {
            line.transform.SetSiblingIndex(data.Type == NotificationType.Alarm ? 0 : _lines.Keys.Count(d => d.Type == NotificationType.Alarm));
        }

        if (data.IsDeletable) {
            _events.Add((data, Time.unscaledTime));
            if (_events.Count > MaxEvents) {
                RemoveLine(_events[0].Data);
            }
        }

        FoldExtra();
    }

    // Сначала прячем старые обычные события, потом нижние предупреждения. Тревоги, вопросы и самое свежее событие видны всегда
    private void FoldExtra() {
        int extra = _lines.Count - MaxLines;
        List<NotificationData> hidden = extra <= 0 ? new List<NotificationData>() : _events.Select(e => e.Data).SkipLast(1)
            .Concat(_lines.Where(l => !l.Key.IsDeletable).OrderByDescending(l => l.Value.transform.GetSiblingIndex()).Select(l => l.Key))
            .Where(d => d.Type is not (NotificationType.Alarm or NotificationType.Question)).Take(extra).ToList();
        foreach ((NotificationData data, NotificationLine line) in _lines) {
            line.gameObject.SetActive(!hidden.Contains(data));
        }

        _moreLine.gameObject.SetActive(hidden.Count > 0);
        if (hidden.Count > 0) {
            _moreLine.SetData(new NotificationData { Type = NotificationType.Warning, Message = Localization.Get("И ещё {0}", hidden.Count), Hint = string.Join("\n", hidden.Select(d => Localization.Get(d.Message))) }, null, null);
            _moreLine.transform.SetAsLastSibling();
        }
    }

    public void UpdateLine(NotificationData data) {
        if (!_lines.TryGetValue(data, out NotificationLine line)) {
            // Повтор события, чью строку уже убрали: важное показываем снова, будничное нет
            if (data.IsDeletable && !data.IsRoutine) {
                AddLine(data);
            }

            return;
        }

        line.SetData(data, RemoveLine, _onFocus);
        int index = _events.FindIndex(e => e.Data == data);
        if (index >= 0) {
            _events[index] = (data, Time.unscaledTime);
        }
    }

    public void RemoveLine(NotificationData data) {
        _events.RemoveAll(e => e.Data == data);
        if (_lines.Remove(data, out var line)) {
            Destroy(line.gameObject);
            FoldExtra();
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
        if (shown.Type != NotificationType.Alarm) {
            _lines[shown].transform.SetAsLastSibling();
        }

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
