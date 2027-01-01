using System;
using UnityEngine;

public interface INotificationsService : IService {
    public Action<NotificationData> NewNotification { get; set; }
    public Action<NotificationData> NotificationChanged { get; set; }
    public Action<NotificationData> NotificationRemoved { get; set; }

    // Событие. message и hint — русские ключи или уже собранный текст: что случилось и что с этим делать
    // onlyFor — если событие касается одного игрока: его приказ не выполнить
    public void Show(NotificationType type, string message, Vector2? position = null, string hint = null, Race? onlyFor = null);
}
