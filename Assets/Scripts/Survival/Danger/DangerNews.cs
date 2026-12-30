namespace Survival {
    // Сообщения игроку об опасностях
    public class DangerNews {
        private readonly INotificationsService _notifications;

        public DangerNews(INotificationsService notifications) {
            _notifications = notifications;
        }

        public void Tell(NotificationType type, string text, params object[] values) {
            string message = values.Length == 0 ? Localization.Get(text) : Localization.Get(text, values);
            _notifications.NewNotification?.Invoke(new NotificationData { Type = type, Message = message, IsDeletable = true });
        }
    }
}
