using System;
using UniRx;

namespace Survival {
    // Началась странная погода. Обычную видно в панели погоды
    public class WeatherWarnings : IDisposable {
        private readonly IWeatherService _weather;
        private readonly INotificationsService _notifications;
        private readonly IDisposable _subscription;

        public WeatherWarnings(IWeatherService weather, INotificationsService notifications) {
            _weather = weather;
            _notifications = notifications;
            _subscription = _weather.Weather.Skip(1).Where(w => w.IsStrange()).Subscribe(Tell);
        }

        public void Dispose() {
            _subscription.Dispose();
        }

        private void Tell(WeatherType weather) => _notifications.Show(NotificationType.Warning, weather.GetNameKey());
    }
}
