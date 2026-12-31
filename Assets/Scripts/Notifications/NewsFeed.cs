using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

// Недавние события. Узнаёт повтор, даже если в нём другое имя или число, чтобы не занимать новую строку
public class NewsFeed {
    // Секунды партии, в игровом часе их тридцать. Повтор продлевает срок: будничная новость звучит один раз, пока не пропадёт на полтора дня
    private const float RoutineTime = 1080f, WarningTime = 240f, AlarmTime = 90f;
    private const string NameEnd = ": ";

    private static readonly Regex Digits = new(@"\d+");

    private readonly List<News> _recent = new();

    // Прежняя запись, если это повтор. В неё уже вписаны новые имена, число и место
    public NotificationData FindRepeat(NotificationData data) {
        _recent.RemoveAll(n => Time.time > n.EndTime);
        string name = GetSettlerName(data.Message), text = name == null ? data.Message : data.Message[(name.Length + NameEnd.Length)..], key = Digits.Replace(text, "#");
        data.IsRoutine = data.Type == NotificationType.Info && name == null;
        float endTime = Time.time + GetLifetime(data);
        News known = _recent.Find(n => n.Key == key && n.Data.Type == data.Type && n.HasNames == (name != null));
        if (known == null) {
            known = new News { Key = key, Data = data, EndTime = endTime };
            if (name != null) {
                known.Names.Add(name);
            }

            _recent.Add(known);
            return null;
        }

        known.EndTime = endTime;
        known.Data.Position = data.Position ?? known.Data.Position;
        if (name == null) {
            known.Data.Message = data.Message;
            known.Data.Count++;
        } else if (!known.Names.Contains(name)) {
            known.Names.Add(name);
            known.Data.Message = string.Join(", ", known.Names) + NameEnd + text;
        }

        return known.Data;
    }

    // Новость о поселенце не будничная: через несколько часов это уже новая беда или радость
    private static float GetLifetime(NotificationData data) => data.IsRoutine ? RoutineTime : data.Type == NotificationType.Alarm ? AlarmTime : WarningTime;

    private static string GetSettlerName(string message) {
        int end = message.IndexOf(NameEnd, System.StringComparison.Ordinal);
        if (end <= 0) {
            return null;
        }

        string name = message[..end];
        return ActiveObjects<AI.Settler>.All.Any(s => Localization.Get(s.Data.names.Name) == name) ? name : null;
    }

    private class News {
        public string Key;
        public NotificationData Data;
        public float EndTime;
        public readonly List<string> Names = new();
        public bool HasNames => Names.Count > 0;
    }
}
