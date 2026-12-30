using UnityEngine;

namespace Survival {
    // Строки о погоде, к которой надо готовиться: опасной, странной и о скором начале сезона
    public class WeatherWarnings : IUpdatable {
        private const float CheckInterval = 1f, StrangeHours = 12f, DangerHours = 8f, SeasonHours = 24f;

        private readonly IWeatherService _weather;
        private readonly IUpdateService _updateService;
        private readonly StickyNotification _coming, _current, _season;
        private float _nextCheck;

        public WeatherWarnings(IWeatherService weather, INotificationsService notifications, IUpdateService updateService) {
            _weather = weather;
            _updateService = updateService;
            _coming = new StickyNotification(notifications, NotificationType.Warning);
            _current = new StickyNotification(notifications, NotificationType.Warning);
            _season = new StickyNotification(notifications, NotificationType.Warning);
            _updateService.Register(this);
        }

        public void Update() {
            if (Time.unscaledTime < _nextCheck) {
                return;
            }

            _nextCheck = Time.unscaledTime + CheckInterval;
            WeatherType now = _weather.Weather.Value;
            _current.Show(now.IsStrange() || IsDangerous(now) ? $"{Capitalize(Localization.Get(now.GetNameKey()))}. {Localization.Get(now.GetHintKey())}" : null, "Сколько это продлится, видно справа вверху");
            ShowComing();
            ShowSeason();
        }

        public void Dispose() {
            _updateService.Unregister(this);
        }

        private void ShowComing() {
            foreach (WeatherForecast forecast in _weather.Forecast) {
                bool isStrange = forecast.Weather.IsStrange();
                if (forecast.HoursLeft <= (isStrange ? StrangeHours : DangerHours) && (isStrange || IsDangerous(forecast.Weather))) {
                    _coming.Show(Localization.Get(isStrange ? "Явление близко, через {0} ч: {1}" : "Через {0} ч: {1}", Mathf.CeilToInt(forecast.HoursLeft), Localization.Get(forecast.Weather.GetNameKey())), forecast.Weather.GetHintKey());
                    return;
                }
            }

            _coming.Show(null);
        }

        private void ShowSeason() {
            float left = (_weather.DaysInSeason - _weather.DayOfSeason + 1) * GameCalendar.HoursInDay - _weather.Hour;
            (string message, string hint) = left > SeasonHours ? default : _weather.Season.Value switch {
                Season.Summer => ("Завтра осень: растениям пора под крышу", "Дождь и холод близко. Выберите растениям тёплую комнату у окна и поставьте там кровати"),
                Season.Autumn => ("Завтра зима: нужны печка и занавески в проёмах", "Соберите дрова, утеплите окна и запасите воду и заряд"),
                Season.Winter => ("Завтра весна: снег растает, станет сыро", "Роботам нужна сухая комната, растения снова могут жить во дворе"),
                _ => default
            };
            _season.Show(Localization.Get(message), hint);
        }

        private bool IsDangerous(WeatherType weather) => weather switch {
            WeatherType.Downpour or WeatherType.Heat or WeatherType.Blizzard => true,
            WeatherType.Frost => _weather.Season.Value != Season.Winter,
            _ => false
        };

        private static string Capitalize(string text) => char.ToUpper(text[0]) + text[1..];
    }
}
