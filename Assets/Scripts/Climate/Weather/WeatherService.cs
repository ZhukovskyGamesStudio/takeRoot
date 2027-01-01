using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace Survival {
    // Сезоны, погода и воздух на улице. Время берётся из игровых часов: если их перевели, погода начинается заново.
    // План погоды составляет хост. Второй игрок живёт по тому же плану и тем же часам, а снег, лужи и воздух сверяет с хостом
    public class WeatherService : IWeatherService, IUpdatable {
        // Больше за кадр само время не проходит
        private const float JumpHours = 0.75f, HoursInForecast = 24f, TwilightHours = 1.5f, FreezingSnow = 0.5f;
        private const float ShareStep = 0.01f, TemperatureStep = 0.05f, HumidityStep = 0.5f;

        private readonly WeatherConfig _config;
        private readonly IIngameTimeService _time;
        private readonly IUpdateService _updateService;
        private readonly IPlayerService _player;
        private readonly float _secondsInHour;
        private readonly GameCalendar _calendar;
        private readonly WeatherPlanner _planner;
        private readonly List<WeatherForecast> _forecast = new();
        private readonly ReactiveProperty<Season> _season = new();
        private readonly ReactiveProperty<WeatherType> _weather = new();

        private float _now;
        private float _temperature, _humidity, _sun, _nightSun;

        // Сколько раз время переводили. Второй игрок по нему узнаёт, что погода началась заново
        private int _jumps;

        public event Action Jumped;

        public IReadOnlyReactiveProperty<Season> Season => _season;
        public IReadOnlyReactiveProperty<WeatherType> Weather => _weather;
        public int DayOfSeason => _calendar.GetSeason(_now).day;
        public int DaysInSeason => _calendar.GetSeason(_now).season.Days;
        public float OutdoorTemperature => _calendar.GetTemperature(_now) + _temperature;
        public float OutdoorHumidity { get; private set; }
        public float Sunlight { get; private set; }
        public float HoursPassed { get; private set; }
        public float HoursOfCurrent => _planner.Current.End - _now;
        public float SnowCover { get; private set; }
        public float Wetness { get; private set; }
        public float Wind { get; private set; }
        public float Hour => Mathf.Repeat(_now, GameCalendar.HoursInDay);
        public SkyLook Sky { get; private set; }

        public IReadOnlyList<WeatherForecast> Forecast {
            get {
                _forecast.Clear();
                foreach (PlannedWeather planned in _planner.Planned) {
                    if (planned.Start > _now && planned.Start - _now <= HoursInForecast) {
                        float middle = (planned.Start + planned.End) / 2f;
                        _forecast.Add(new WeatherForecast { Weather = planned.Weather, HoursLeft = planned.Start - _now, Temperature = _calendar.GetTemperature(middle) + _config.Get(planned.Weather).Temperature });
                    }
                }

                return _forecast;
            }
        }

        public WeatherService(WeatherConfig config, IIngameTimeService time, IngameTimeConfig timeConfig, IUpdateService updateService, IPlayerService player, ISharingService sharing) {
            _config = config;
            _time = time;
            _updateService = updateService;
            _player = player;
            _secondsInHour = timeConfig.IngameDayInMinutes * 60f / GameCalendar.HoursInDay;
            _calendar = new GameCalendar(config);
            _planner = new WeatherPlanner(config, _calendar, new System.Random());
            _now = ReadTime();
            // У второго игрока это погода до первых вестей от хоста: она пропадёт ещё на экране загрузки
            Restart();
            _jumps = player.IsHost ? 1 : 0;
            sharing.Share("weather", Write, Read);
            _updateService.Register(this);
        }

        public void Update() {
            float now = ReadTime();
            HoursPassed = now - _now;
            _now = now;
            bool isJump = HoursPassed < 0f || HoursPassed > JumpHours;
            if (isJump) {
                HoursPassed = 0f;
            }

            // Второй игрок узнает о новой погоде от хоста
            if (isJump && _player.IsHost) {
                _jumps++;
                Restart();
                Jumped?.Invoke();
                return;
            }

            if (_player.IsHost ? _planner.Advance(_now) : _planner.Follow(_now)) {
                _weather.Value = _planner.Current.Weather;
            }

            _season.Value = _calendar.GetSeason(_now).season.Season;
            Blend(1f - Mathf.Exp(-HoursPassed / _config.ChangeHours));
            ChangeGround(HoursPassed);
        }

        public void Force(WeatherType weather, float hours) {
            _planner.Force(weather, _now, hours);
            _weather.Value = weather;
        }

        public void SetDay(int day) {
            _time.SetTime(day, _time.IngameTimeData.TimeOfDayInSeconds.Value);
            Update();
        }

        public void Dispose() {
            _updateService.Unregister(this);
        }

        private void Write(SharedWriter writer) {
            writer.Write(_jumps);
            writer.Write((byte)_planner.Planned.Count);
            foreach (PlannedWeather planned in _planner.Planned) {
                writer.Write((byte)planned.Weather);
                writer.Write(planned.Start);
                writer.Write(planned.End);
            }

            writer.WriteRounded(_temperature, TemperatureStep);
            writer.WriteRounded(_humidity, HumidityStep);
            writer.WriteRounded(_sun, ShareStep);
            writer.WriteRounded(_nightSun, ShareStep);
            writer.WriteRounded(Wind, ShareStep);
            writer.WriteRounded(SnowCover, ShareStep);
            writer.WriteRounded(Wetness, ShareStep);
            WriteColor(writer, Sky.Tint);
            WriteColor(writer, Sky.Glow);
            writer.WriteRounded(Sky.Sunrise, ShareStep);
            writer.WriteRounded(Sky.Sunset, ShareStep);
        }

        private void Read(SharedReader reader) {
            int jumps = reader.ReadInt32();
            bool isJump = jumps != _jumps;
            _jumps = jumps;
            PlannedWeather[] planned = new PlannedWeather[reader.ReadByte()];
            for (int i = 0; i < planned.Length; i++) {
                planned[i] = new PlannedWeather { Weather = (WeatherType)reader.ReadByte(), Start = reader.ReadSingle(), End = reader.ReadSingle() };
            }

            if (isJump) {
                _now = ReadTime();
            }

            _planner.Replace(planned);
            _planner.Follow(_now);
            _weather.Value = _planner.Current.Weather;
            _season.Value = _calendar.GetSeason(_now).season.Season;
            _temperature = reader.ReadRounded(TemperatureStep);
            _humidity = reader.ReadRounded(HumidityStep);
            _sun = reader.ReadRounded(ShareStep);
            _nightSun = reader.ReadRounded(ShareStep);
            Wind = reader.ReadRounded(ShareStep);
            SnowCover = reader.ReadRounded(ShareStep);
            Wetness = reader.ReadRounded(ShareStep);
            Sky = new SkyLook { Tint = ReadColor(reader), Glow = ReadColor(reader), Sunrise = reader.ReadRounded(ShareStep), Sunset = reader.ReadRounded(ShareStep) };
            if (isJump) {
                Blend(0f);
                Jumped?.Invoke();
            }
        }

        private static void WriteColor(SharedWriter writer, Color color) {
            writer.WriteRounded(color.r, ShareStep);
            writer.WriteRounded(color.g, ShareStep);
            writer.WriteRounded(color.b, ShareStep);
            writer.WriteRounded(color.a, ShareStep);
        }

        private static Color ReadColor(SharedReader reader) => new(reader.ReadRounded(ShareStep), reader.ReadRounded(ShareStep), reader.ReadRounded(ShareStep), reader.ReadRounded(ShareStep));

        private float ReadTime() => (_time.IngameTimeData.Day.Value - 1) * GameCalendar.HoursInDay + _time.IngameTimeData.TimeOfDayInSeconds.Value / _secondsInHour;

        private void Restart() {
            _planner.Restart(_now);
            _weather.Value = _planner.Current.Weather;
            _season.Value = _calendar.GetSeason(_now).season.Season;
            SnowCover = _season.Value == Survival.Season.Winter ? _config.WinterSnow : 0f;
            Wetness = 0f;
            Blend(1f);
        }

        // share — какую часть пути к новой погоде пройти
        private void Blend(float share) {
            WeatherSettings weather = _config.Get(_weather.Value);
            (SeasonSettings season, int _) = _calendar.GetSeason(_now);
            _temperature = Mathf.Lerp(_temperature, weather.Temperature, share);
            _humidity = Mathf.Lerp(_humidity, weather.FixedHumidity > 0f ? weather.FixedHumidity : season.Humidity + weather.Humidity, share);
            _sun = Mathf.Lerp(_sun, weather.Sun * season.Sun, share);
            _nightSun = Mathf.Lerp(_nightSun, weather.NightSun, share);
            Wind = Mathf.Lerp(Wind, weather.Wind, share);
            float day = GetDayPart(season);
            // Ночью воздух сырее
            const float nightDamp = 10f;
            OutdoorHumidity = Mathf.Clamp(_humidity + (weather.FixedHumidity > 0f ? 0f : (1f - day) * nightDamp), 5f, 100f);
            Sunlight = Mathf.Max(day * _sun, _nightSun);
            Sky = new SkyLook {
                Tint = Color.Lerp(Sky.Tint, weather.Tint * season.Tint, share), Glow = Color.Lerp(Sky.Glow, weather.Glow, share),
                Sunrise = Mathf.Lerp(Sky.Sunrise, season.Sunrise, share), Sunset = Mathf.Lerp(Sky.Sunset, season.Sunset, share)
            };
        }

        // 1 днём, 0 ночью, сумерки между ними
        private float GetDayPart(SeasonSettings season) {
            return Mathf.Clamp01(Mathf.Min((Hour - season.Sunrise) / TwilightHours + 0.5f, (season.Sunset - Hour) / TwilightHours + 0.5f));
        }

        private void ChangeGround(float hours) {
            float temperature = OutdoorTemperature;
            bool isRain = _weather.Value is WeatherType.Rain or WeatherType.Downpour or WeatherType.CopperRain;
            float snow = temperature > FreezingSnow ? 0f : _weather.Value switch {
                WeatherType.Snow => _config.SnowPerHour,
                WeatherType.Blizzard => _config.BlizzardPerHour,
                _ => 0f
            };
            const float rainMelts = 3f;
            float melt = Mathf.Max(0f, temperature) * _config.MeltPerDegree * (isRain ? rainMelts : 1f);
            bool isMelting = melt > 0f && SnowCover > 0f;
            SnowCover = Mathf.Clamp01(SnowCover + (snow - melt) * hours);
            float wet = isRain ? _config.WetPerHour : isMelting ? _config.DryPerHour : -_config.DryPerHour * (0.5f + Sunlight);
            Wetness = Mathf.Clamp01(Wetness + wet * hours);
        }
    }
}
