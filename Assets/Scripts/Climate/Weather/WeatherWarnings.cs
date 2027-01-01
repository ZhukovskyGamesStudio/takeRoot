using System;
using UniRx;

namespace Survival {
    // Началась погода, которую нельзя проспать: опасная или странная. Прогноз и сезон стоят в панели погоды
    public class WeatherWarnings : IDisposable {
        private readonly IWeatherService _weather;
        private readonly INotificationsService _notifications;
        private readonly IDisposable _subscription;

        public WeatherWarnings(IWeatherService weather, INotificationsService notifications) {
            _weather = weather;
            _notifications = notifications;
            _subscription = _weather.Weather.Skip(1).Where(w => w.IsStrange() || IsDangerous(w)).Subscribe(Tell);
        }

        public void Dispose() {
            _subscription.Dispose();
        }

        private void Tell(WeatherType weather) => _notifications.Show(NotificationType.Warning, Phrase.Of("Погода: {0}", weather.GetNameKey()));

        private bool IsDangerous(WeatherType weather) => weather switch {
            WeatherType.Downpour or WeatherType.Heat or WeatherType.Blizzard => true,
            WeatherType.Frost => _weather.Season.Value != Season.Winter,
            _ => false
        };
    }
}
