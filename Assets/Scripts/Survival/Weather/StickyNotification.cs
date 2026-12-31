using UnityEngine;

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
        public void Show(string message, string hint = null, Vector2? place = null) {
            if (_shown?.Message == message) {
                if (_shown != null) {
                    _shown.Position = place;
                }

                return;
            }

            if (message == null) {
                _notifications.NotificationRemoved?.Invoke(_shown);
                _shown = null;
            } else if (_shown == null) {
                _shown = new NotificationData { Type = _type, Message = message, Hint = hint, Position = place };
                _notifications.NewNotification?.Invoke(_shown);
            } else {
                _shown.Message = message;
                _shown.Hint = hint;
                _shown.Position = place;
                _notifications.NotificationChanged?.Invoke(_shown);
            }
        }
    }
}
