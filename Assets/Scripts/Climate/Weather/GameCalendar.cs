using System.Linq;
using UnityEngine;

namespace Survival {
    // Какой сезон в какой день. Год повторяется
    public class GameCalendar {
        public const float HoursInDay = 24f;

        private readonly WeatherConfig _config;
        private readonly int _daysInYear;

        public GameCalendar(WeatherConfig config) {
            _config = config;
            _daysInYear = config.Seasons.Sum(s => s.Days);
        }

        // day — с единицы, hours — от начала первого дня
        public (SeasonSettings season, int day) GetSeason(int day) {
            int left = (Mathf.Max(day, 1) - 1) % _daysInYear;
            foreach (SeasonSettings season in _config.Seasons) {
                if (left < season.Days) {
                    return (season, left + 1);
                }

                left -= season.Days;
            }

            return (_config.Seasons[0], 1);
        }

        public (SeasonSettings season, int day) GetSeason(float hours) => GetSeason(Mathf.FloorToInt(hours / HoursInDay) + 1);

        // Без погоды: только сезон и время суток
        public float GetTemperature(float hours) {
            const float warmestHour = 15f;
            (SeasonSettings season, int day) = GetSeason(hours);
            float hour = Mathf.Repeat(hours, HoursInDay), part = (day - 1 + hour / HoursInDay) / season.Days;
            return Mathf.Lerp(season.StartTemperature, season.EndTemperature, part) + season.DailySwing * Mathf.Cos((hour - warmestHour) / HoursInDay * 2f * Mathf.PI);
        }
    }
}
