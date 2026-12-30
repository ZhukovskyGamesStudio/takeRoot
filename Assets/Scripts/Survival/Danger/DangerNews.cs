using UnityEngine;

namespace Survival {
    // Сообщения игроку об опасностях
    public class DangerNews {
        private readonly INotificationsService _notifications;

        public DangerNews(INotificationsService notifications) {
            _notifications = notifications;
        }

        public void Tell(NotificationType type, string text, params object[] values) {
            string message = values.Length == 0 ? Localization.Get(text) : Localization.Get(text, values);
            _notifications.Show(type, message);
        }

        // Клик по сообщению ведёт камеру к месту, совет говорит, что делать
        public void TellAt(Vector2 place, string hint, NotificationType type, string text, params object[] values) {
            string message = values.Length == 0 ? Localization.Get(text) : Localization.Get(text, values);
            _notifications.Show(type, message, place, hint == null ? null : Localization.Get(hint));
        }
    }
}
