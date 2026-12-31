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

        // Клик по сообщению ведёт камеру к месту, если оно одно, совет говорит, что делать
        public void Tell(string hint, NotificationType type, string text, params object[] values) => TellAt(null, hint, type, text, values);

        public void TellAt(Vector2? place, string hint, NotificationType type, string text, params object[] values) {
            string message = values.Length == 0 ? Localization.Get(text) : Localization.Get(text, values);
            _notifications.Show(type, message, place, hint == null ? null : Localization.Get(hint));
        }
    }
}
