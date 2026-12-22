using System;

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
        NewNotification?.Invoke(new NotificationData {
            Type = NotificationType.Alarm,
            Message = "Кто-то приближается!",
            IsDeletable = true
        });
    }

    public void Dispose() {
        _occurenceService.OnOccurenceSpawn -= ShowOccurenceNotification;
    }
}
