using System;
using UnityEngine;

public class NotificationsService : INotificationsService, IDisposable {
    private readonly IOccurenceService _occurenceService;

    public Action<NotificationData> NewNotification { get; set; }
    public Action<NotificationData> NotificationChanged { get; set; }
    public Action<NotificationData> NotificationRemoved { get; set; }

    public NotificationsService(IOccurenceService occurenceService) {
        _occurenceService = occurenceService;
        _occurenceService.OnOccurenceSpawn += ShowOccurenceNotification;
    }

    private void ShowOccurenceNotification(OccurenceConfig occurenceConfig) {
        Show(NotificationType.Alarm, "Кто-то приближается!", hint: "Уведите своих в дом");
    }

    public void Show(NotificationType type, string message, Vector2? position = null, string hint = null) {
        NewNotification?.Invoke(new NotificationData { Type = type, Message = message, IsDeletable = true, Position = position, Hint = hint });
    }

    public void Dispose() {
        _occurenceService.OnOccurenceSpawn -= ShowOccurenceNotification;
    }
}
