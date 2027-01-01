using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

// Недавние события. Узнаёт повтор, даже если в нём другое имя или число, чтобы не занимать новую строку
public class NewsFeed {
    // Секунды партии, в игровом часе их тридцать. Повтор продлевает срок: будничная новость звучит один раз, пока не пропадёт на три дня
    private const float RoutineTime = 2160f, WarningTime = 240f, AlarmTime = 90f;

    private static readonly Regex Digits = new(@"\d+");

    private readonly List<News> _recent = new();

    // Прежняя запись, если это повтор. В неё уже вписаны новые имена, число и место
    public NotificationData FindRepeat(NotificationData data) {
        _recent.RemoveAll(n => Time.time > n.EndTime);
        string name = GetSettlerName(data.Message), key = Digits.Replace((name == null ? data.Message : data.Message.WithSubject("")).ToString(), "#");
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
            known.Data.Message = data.Message.WithSubject(Phrase.Join(", ", known.Names.Select(n => (Phrase)n)));
        }

        return known.Data;
    }

    // Новость о поселенце не будничная: через несколько часов это уже новая беда или радость
    private static float GetLifetime(NotificationData data) => data.IsRoutine ? RoutineTime : data.Type == NotificationType.Alarm ? AlarmTime : WarningTime;

    private static string GetSettlerName(Phrase message) => ActiveObjects<AI.Settler>.All.Any(s => s.Data.names.Name == message.Subject) ? message.Subject : null;

    private class News {
        public string Key;
        public NotificationData Data;
        public float EndTime;
        public readonly List<string> Names = new();
        public bool HasNames => Names.Count > 0;
    }
}
