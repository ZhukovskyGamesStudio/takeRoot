using UnityEngine;

namespace Survival {
    // Сообщения игроку об опасностях
    public class DangerNews {
        private readonly INotificationsService _notifications;

        public DangerNews(INotificationsService notifications) {
            _notifications = notifications;
        }

        // Строка, которая висит, пока опасность не прошла
        public StickyNotification CreateSticky(NotificationType type) => new(_notifications, type);

        // Клик по сообщению ведёт камеру к месту, если оно одно
        public void Tell(NotificationType type, string text, params object[] values) => TellAt(null, type, text, values);

        public void TellAt(Vector2? place, NotificationType type, string text, params object[] values) {
            _notifications.Show(type, Phrase.Of(text, values), place);
        }
    }
}
