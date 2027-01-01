using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace Survival {
    public class WeatherPresenter : TimedPresenter {
        private const float Interval = 0.5f;
        private const int Cells = 4;

        // За столько часов до беды строка краснеет
        private const float UrgentHours = 12f;

        private readonly WeatherView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IWeatherService _weather;
        private readonly ICityDecayService _decay;
        private readonly CityDecayConfig _decayConfig;
        private readonly ICrowdService _crowd;
        private readonly IShelterService _shelter;
        private readonly INetworkService _network;
        private readonly List<WarningLineData> _warnings = new();

        public WeatherPresenter(WeatherView view, SurvivalUiConfig config, IWeatherService weather, ICityDecayService decay, CityDecayConfig decayConfig, ICrowdService crowd, IShelterService shelter, INetworkService network, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _weather = weather;
            _decay = decay;
            _decayConfig = decayConfig;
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
            // Цвет — по тому же целому числу, что на экране
            float temperature = Mathf.Round(_weather.OutdoorTemperature);
            _view.SetWeather(_config.GetIcon(weather), temperature.ToDegrees(), _config.GetComfortColor(comfort.GetTemperature(temperature)), Localization.Get(weather.GetNameKey()),
                weather.IsStrange() ? _config.Strange : _config.Text, Localization.Get("Влажность {0} %", Mathf.RoundToInt(_weather.OutdoorHumidity)));
            _view.SetSeason(_config.GetIcon(season), Localization.Get("{0}, день {1} из {2}", season.GetNameKey(), _weather.DayOfSeason, _weather.DaysInSeason));
        }

        private void ShowForecast(Comfort comfort) {
            _view.SetForecast(_weather.Forecast.Take(Cells).Select(f => GetCell(f, comfort)).ToList());
        }

        private ForecastData GetCell(WeatherForecast forecast, Comfort comfort) {
            return new ForecastData {
                Icon = _config.GetIcon(forecast.Weather),
                Temperature = forecast.Temperature.ToDegrees(),
                Color = _config.GetComfortColor(comfort.GetTemperature(Mathf.Round(forecast.Temperature))),
                Hours = Localization.Get("{0} ч", forecast.Hours),
                IsStrange = forecast.Weather.IsStrange(),
                Hint = Localization.Get("{0} через {1} ч", forecast.Weather.GetNameKey(), forecast.Hours)
            };
        }

        private void ShowHiding(bool isAlarm) {
            _view.SetHiding(isAlarm ? "Отбой тревоги (X)" : "Затаиться (X)", isAlarm ? _config.Bad : _config.Text);
        }

        private void AddCrowd() {
            if (!_crowd.IsPassing && _crowd.HoursToCrowd == null) {
                return;
            }

            float hours = _crowd.HoursToCrowd ?? 0f;
            _warnings.Add(new WarningLineData {
                Text = _crowd.IsPassing ? Localization.Get("Толпа рядом") : Localization.Get("Толпа через {0}", DecayText.GetTime(hours)),
                Color = _crowd.IsPassing || hours < UrgentHours ? _config.Bad : _config.Text
            });
        }

        // По каждой сети только ближайшее
        private void AddDecay() {
            foreach (CityDecayStep step in _decay.Upcoming.Where(s => s.HoursLeft <= _decayConfig.WarningHours).GroupBy(s => DecayText.GetNameKey(s.Kind)).Select(g => g.OrderBy(s => s.HoursLeft).First()).OrderBy(s => s.HoursLeft)) {
                _warnings.Add(new WarningLineData { Text = DecayText.Get(step), Color = step.HoursLeft < UrgentHours ? _config.Bad : _config.Text });
            }
        }
    }
}
