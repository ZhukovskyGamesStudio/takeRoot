using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace Survival {
    public class WeatherPresenter : TimedPresenter {
        private const float Interval = 0.5f;
        private const int Cells = 4;

        // За столько часов до отключения строка краснеет
        private const float UrgentHours = 12f;

        private readonly WeatherView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IWeatherService _weather;
        private readonly ICityDecayService _decay;
        private readonly ICrowdService _crowd;
        private readonly IShelterService _shelter;
        private readonly INetworkService _network;
        private readonly List<WarningLineData> _warnings = new();

        public WeatherPresenter(WeatherView view, SurvivalUiConfig config, IWeatherService weather, ICityDecayService decay, ICrowdService crowd, IShelterService shelter, INetworkService network, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _weather = weather;
            _decay = decay;
            _crowd = crowd;
            _shelter = shelter;
            _network = network;
            _view.Init(() => _shelter.SetAlarm(!_shelter.IsAlarm.Value));
            _shelter.IsAlarm.Subscribe(ShowHiding).AddTo(Subscriptions);
        }

        protected override void Refresh() {
            Comfort comfort = Comfort.Get(_network.MyRace.Value);
            ShowNow(comfort);
            ShowForecast(comfort);
            _warnings.Clear();
            AddCrowd();
            AddDecay();
            _view.SetWarnings(_warnings);
        }

        private void ShowNow(Comfort comfort) {
            WeatherType weather = _weather.Weather.Value;
            Season season = _weather.Season.Value;
            // Цвет и слова — по тому же целому числу, что на экране
            float temperature = Mathf.Round(_weather.OutdoorTemperature), humidity = _weather.OutdoorHumidity;
            string forUs = _network.MyRace.Value == Race.Plants ? "Растениям на улице {0}" : "Роботам на улице {0}";
            string hint = Localization.Get(weather.GetHintKey()) + "\n" + Localization.Get(forUs, ComfortText.Get(comfort, temperature, humidity)) + "\n" +
                Localization.Get("Влажность {0} %", Mathf.RoundToInt(humidity));
            _view.SetWeather(_config.GetIcon(weather), temperature.ToDegrees(), _config.GetComfortColor(comfort.GetTemperature(temperature)), Localization.Get(weather.GetNameKey()),
                weather.IsStrange() ? _config.Strange : _config.Text, hint);
            _view.SetSeason(_config.GetIcon(season), Localization.Get("{0}, день {1} из {2}", season.GetNameKey(), _weather.DayOfSeason, _weather.DaysInSeason));
        }

        private void ShowForecast(Comfort comfort) {
            _view.SetForecast(_weather.Forecast.Take(Cells).Select(f => GetCell(f, comfort)).ToList());
        }

        private ForecastData GetCell(WeatherForecast forecast, Comfort comfort) {
            int hours = Mathf.Max(1, Mathf.RoundToInt(forecast.HoursLeft));
            return new ForecastData {
                Icon = _config.GetIcon(forecast.Weather),
                Temperature = forecast.Temperature.ToDegrees(),
                Color = _config.GetComfortColor(comfort.GetTemperature(Mathf.Round(forecast.Temperature))),
                Hours = Localization.Get("через {0} ч", hours),
                IsStrange = forecast.Weather.IsStrange(),
                Hint = Localization.Get("Через {0} ч: {1}, {2}", hours, forecast.Weather.GetNameKey(), forecast.Temperature.ToDegrees()) + "\n" + Localization.Get(forecast.Weather.GetHintKey())
            };
        }

        private void ShowHiding(bool isAlarm) {
            _view.SetHiding(Localization.Get(isAlarm ? "Отбой тревоги (X)" : "Затаиться (X)"), isAlarm ? _config.Bad : _config.Text,
                Localization.Get("Все прячутся по домам, не шумят и гасят свет. Помогает против толпы и медведя"));
        }

        private void AddCrowd() {
            if (!_crowd.IsPassing && _crowd.HoursToCrowd == null) {
                return;
            }

            float hours = _crowd.HoursToCrowd ?? 0f;
            _warnings.Add(new WarningLineData {
                Text = _crowd.IsPassing ? Localization.Get(_shelter.IsAlarm.Value ? "Толпа рядом, все прячутся" : "Толпа рядом, прячьтесь") : Localization.Get("Толпа людей через {0}", DecayText.GetTime(hours)),
                Color = _crowd.IsPassing || hours < UrgentHours ? _config.Bad : _config.Text,
                Hint = Localization.Get("Обезумевшие люди пройдут по улицам. Драться с ними бесполезно: уведите всех в дома и затаитесь")
            });
        }

        private void AddDecay() {
            List<CityDecayStep> steps = _decay.Upcoming.OrderBy(s => s.HoursLeft).ToList();
            if (steps.Count == 0) {
                return;
            }

            _warnings.Add(new WarningLineData {
                Text = DecayText.Get(steps[0]),
                Color = steps[0].HoursLeft < UrgentHours ? _config.Bad : _config.Text,
                Hint = string.Join("\n", steps.Select(DecayText.Get)) + "\n" + Localization.Get(DecayText.GetAdviceKey(steps[0].Kind))
            });
        }
    }
}
