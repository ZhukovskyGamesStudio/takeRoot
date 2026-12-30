namespace Survival {
    // Строка, которая висит, пока есть причина, и меняется вместе с ней
    public class StickyNotification {
        private readonly INotificationsService _notifications;
        private readonly NotificationType _type;
        private NotificationData _shown;

        public StickyNotification(INotificationsService notifications, NotificationType type) {
            _notifications = notifications;
            _type = type;
        }

        // null убирает строку
        public void Show(string message) {
            if (_shown?.Message == message) {
                return;
            }

            if (message == null) {
                _notifications.NotificationRemoved?.Invoke(_shown);
                _shown = null;
            } else if (_shown == null) {
                _shown = new NotificationData { Type = _type, Message = message };
                _notifications.NewNotification?.Invoke(_shown);
            } else {
                _shown.Message = message;
                _notifications.NotificationChanged?.Invoke(_shown);
            }
        }
    }
}
