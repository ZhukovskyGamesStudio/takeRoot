using System;
using UnityEngine;

public interface INotificationsService : IService {
    public Action<NotificationData> NewNotification { get; set; }
    public Action<NotificationData> NotificationChanged { get; set; }
    public Action<NotificationData> NotificationRemoved { get; set; }

    // Событие партии: что случилось и что с этим делать. Считает его хост, видят оба игрока. У второго игрока вызов ничего не делает:
    // к нему придёт то же самое от хоста. onlyFor — чьё это дело, null — общее. В соло видно всё
    public void Show(NotificationType type, Phrase message, Vector2? position = null, Phrase hint = null, Race? onlyFor = null);
}
