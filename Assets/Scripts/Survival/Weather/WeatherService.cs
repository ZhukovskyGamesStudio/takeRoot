using System.Collections.Generic;
using UniRx;

namespace Survival {
    // Каркас: вечное ясное лето
    public class WeatherService : IWeatherService {
        private readonly ReactiveProperty<Season> _season = new(Survival.Season.Summer);
        private readonly ReactiveProperty<WeatherType> _weather = new(WeatherType.Clear);

        public IReadOnlyReactiveProperty<Season> Season => _season;
        public IReadOnlyReactiveProperty<WeatherType> Weather => _weather;
        public int DayOfSeason => 1;
        public int DaysInSeason => 6;
        public float OutdoorTemperature => 22f;
        public float OutdoorHumidity => 55f;
        public float Sunlight => 1f;
        public IReadOnlyList<WeatherForecast> Forecast { get; } = new List<WeatherForecast>();
        public float SnowCover => 0f;
        public float HoursOfCurrent => 12f;
        public float Wetness => 0f;
        public float Wind => 0f;

        public void Force(WeatherType weather, float hours) {
            _weather.Value = weather;
        }

        public void SetDay(int day) {
        }
    }
}
