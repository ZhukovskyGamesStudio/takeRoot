using UnityEngine;

namespace Survival {
    // Строки о погоде, к которой надо готовиться: опасной, странной и о скором начале сезона
    public class WeatherWarnings : IUpdatable {
        private const float CheckInterval = 1f, StrangeHours = 12f, DangerHours = 8f, SeasonHours = 24f;

        private readonly IWeatherService _weather;
        private readonly IUpdateService _updateService;
        private readonly StickyNotification _sky, _season;
        private float _nextCheck;

        public WeatherWarnings(IWeatherService weather, INotificationsService notifications, IUpdateService updateService) {
            _weather = weather;
            _updateService = updateService;
            _sky = new StickyNotification(notifications, NotificationType.Warning);
            _season = new StickyNotification(notifications, NotificationType.Warning);
            _updateService.Register(this);
        }

        public void Update() {
            if (Time.unscaledTime < _nextCheck) {
                return;
            }

            _nextCheck = Time.unscaledTime + CheckInterval;
            WeatherType now = _weather.Weather.Value;
            // Ожидание, сама погода и то, что за ней, — одна строка
            (string coming, string hint) = GetComing();
            if (now.IsStrange() || IsDangerous(now)) {
                string current = $"{Capitalize(Localization.Get(now.GetNameKey()))}. {Localization.Get(now.GetHintKey())}";
                _sky.Show(coming == null ? current : current + " " + coming, "Сколько это продлится, видно справа вверху");
            } else {
                _sky.Show(coming, hint);
            }

            ShowSeason();
        }

        public void Dispose() {
            _updateService.Unregister(this);
        }

        private (string message, string hint) GetComing() {
            foreach (WeatherForecast forecast in _weather.Forecast) {
                bool isStrange = forecast.Weather.IsStrange();
                if (forecast.HoursLeft <= (isStrange ? StrangeHours : DangerHours) && (isStrange || IsDangerous(forecast.Weather))) {
                    return (Localization.Get(isStrange ? "Явление близко, через {0} ч: {1}" : "Через {0} ч: {1}", forecast.Hours, Localization.Get(forecast.Weather.GetNameKey())), forecast.Weather.GetHintKey());
                }
            }

            return default;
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
