using System;
using UnityEngine;

public class NotificationsService : INotificationsService, IDisposable {
    private readonly IOccurenceService _occurenceService;
    private readonly INetworkService _network;
    private readonly NewsFeed _feed = new();

    public Action<NotificationData> NewNotification { get; set; }
    public Action<NotificationData> NotificationChanged { get; set; }
    public Action<NotificationData> NotificationRemoved { get; set; }

    public NotificationsService(IOccurenceService occurenceService, INetworkService network) {
        _network = network;
        _occurenceService = occurenceService;
        _occurenceService.OnOccurenceSpawn += ShowOccurenceNotification;
    }

    private void ShowOccurenceNotification(OccurenceConfig occurenceConfig) {
        Show(NotificationType.Alarm, "Кто-то приближается!", hint: "Уведите своих в дом");
    }

    public void Show(NotificationType type, string message, Vector2? position = null, string hint = null, Race? onlyFor = null) {
        if (onlyFor.HasValue && !DevFlags.IsFakeOnline && onlyFor != _network.MyRace.Value) {
            return;
        }

        NotificationData data = new() { Type = type, Message = message, IsDeletable = true, Position = position, Hint = hint };
        if (_feed.FindRepeat(data) is { } repeated) {
            NotificationChanged?.Invoke(repeated);
        } else {
            NewNotification?.Invoke(data);
        }
    }

    public void Dispose() {
        _occurenceService.OnOccurenceSpawn -= ShowOccurenceNotification;
    }
}
