using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Survival {
    // Какие погоды сменят друг друга в ближайшие сутки с запасом. По этому же списку делают прогноз, поэтому он не врёт
    public class WeatherPlanner {
        private const float HoursAhead = 30f, ColdForRain = 0.5f, WarmForSnow = 2f, ColdForFrost = 9f;

        private static readonly WeatherType[] AnySeason = { WeatherType.QuietHour, WeatherType.SecondMoon }, Warm = { WeatherType.CopperRain }, Cold = { WeatherType.ReversedSnow };

        private readonly WeatherConfig _config;
        private readonly GameCalendar _calendar;
        private readonly Random _random;
        private readonly List<PlannedWeather> _planned = new();
        private WeatherType? _lastStrange;
        private float _nextStrange;

        public PlannedWeather Current => _planned[0];
        public IReadOnlyList<PlannedWeather> Planned => _planned;

        public WeatherPlanner(WeatherConfig config, GameCalendar calendar, Random random) {
            _config = config;
            _calendar = calendar;
            _random = random;
            _nextStrange = config.FirstStrangeHour;
        }

        // Время перемотали: прошлые планы ни к чему
        public void Restart(float now) {
            _planned.Clear();
            _nextStrange = Mathf.Max(_config.FirstStrangeHour, now + Range(_config.HoursBetweenStrange.x / 3f, _config.HoursBetweenStrange.y / 2f));
            Advance(now);
        }

        // Возвращает, сменилась ли погода
        public bool Advance(float now) {
            int gone = _planned.RemoveAll(p => p.End <= now);
            while (_planned.Count == 0 || _planned[^1].End < now + HoursAhead) {
                _planned.Add(CreateNext(_planned.Count == 0 ? now : _planned[^1].End));
            }

            return gone > 0;
        }

        // У второго игрока: план составил хост, здесь он только проходит. Последняя погода держится, пока не пришло продолжение
        public bool Follow(float now) {
            bool isGone = false;
            while (_planned.Count > 1 && _planned[0].End <= now) {
                _planned.RemoveAt(0);
                isGone = true;
            }

            return isGone;
        }

        public void Replace(IEnumerable<PlannedWeather> planned) {
            _planned.Clear();
            _planned.AddRange(planned);
        }

        // Всё запланированное сдвигается на потом
        public void Force(WeatherType weather, float now, float hours) {
            _planned.Clear();
            _planned.Add(new PlannedWeather { Weather = weather, Start = now, End = now + hours });
            Advance(now);
        }

        private PlannedWeather CreateNext(float start) {
            (SeasonSettings season, int day) = _calendar.GetSeason(start);
            float hour = Mathf.Repeat(start, GameCalendar.HoursInDay), limit = float.MaxValue;
            if (start >= _nextStrange) {
                WeatherSettings strange = PickStrange(start);
                if (strange.CanStart(hour)) {
                    _lastStrange = strange.Weather;
                    _nextStrange = start + Range(_config.HoursBetweenStrange.x, _config.HoursBetweenStrange.y);
                    return Create(strange, start, limit);
                }

                // Дотянуть обычной погодой до вечера
                limit = start + Mathf.Repeat(strange.FromHour - hour, GameCalendar.HoursInDay) + 0.1f;
            }

            // Первая погода сезона: по ней видно, что он сменился
            float seasonStart = Mathf.Floor(start / GameCalendar.HoursInDay) * GameCalendar.HoursInDay;
            bool isOpening = day == 1 && !_planned.Any(p => p.End > seasonStart && p.Weather == season.Opening) && (_planned.Count > 0 || hour < GameCalendar.HoursInDay / 2f);
            if (isOpening) {
                return Create(_config.Get(season.Opening), start, limit);
            }

            float temperature = _calendar.GetTemperature(start);
            WeatherType? last = _planned.Count > 0 ? _planned[^1].Weather : null;
            List<(WeatherSettings settings, float weight)> suitable = season.Weathers.Select(c => (settings: _config.Get(ReplaceByTemperature(c.Weather, temperature)), weight: c.Weight))
                .Where(c => c.settings.CanStart(hour) && c.settings.Weather != last && (c.settings.Weather != WeatherType.Frost || temperature < ColdForFrost)).ToList();
            float roll = Range(0f, suitable.Sum(c => c.weight));
            foreach ((WeatherSettings settings, float weight) in suitable) {
                roll -= weight;
                if (roll <= 0f) {
                    return Create(settings, start, limit);
                }
            }

            return Create(_config.Get(WeatherType.Cloudy), start, limit);
        }

        // Выпадает то, что может выпасть при такой температуре
        private static WeatherType ReplaceByTemperature(WeatherType weather, float temperature) => weather switch {
            WeatherType.Rain when temperature < ColdForRain => WeatherType.Snow,
            WeatherType.Downpour when temperature < ColdForRain => WeatherType.Snow,
            WeatherType.Snow or WeatherType.Blizzard when temperature > WarmForSnow => WeatherType.Rain,
            _ => weather
        };

        private WeatherSettings PickStrange(float start) {
            const float freezing = 1f;
            List<WeatherType> suitable = AnySeason.Concat(_calendar.GetTemperature(start) > freezing ? Warm : Cold).Where(w => w != _lastStrange).ToList();
            // Пока ждём нужного часа, выбор не должен меняться
            return _config.Get(suitable[Mathf.FloorToInt(_nextStrange) % suitable.Count]);
        }

        private PlannedWeather Create(WeatherSettings settings, float start, float limit) {
            return new PlannedWeather { Weather = settings.Weather, Start = start, End = Mathf.Min(start + Range(settings.MinHours, settings.MaxHours), Mathf.Max(limit, start + 0.5f)) };
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }

    // Часы от начала первого дня
    public struct PlannedWeather {
        public WeatherType Weather;
        public float Start, End;
    }
}
