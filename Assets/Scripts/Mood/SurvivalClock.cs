namespace Survival {
    // Игровые часы: сутки всегда делятся на 24 часа, сколько бы минут они ни длились
    public class SurvivalClock {
        public const float HoursInDay = 24f;

        private readonly IIngameTimeService _time;
        private readonly IngameTimeConfig _config;

        public SurvivalClock(IIngameTimeService time, IConfigsProvider configs) {
            _time = time;
            _config = configs.Get<IngameTimeConfig>();
        }

        public float SecondsInHour => _config.IngameDayInMinutes * 60f / HoursInDay;
        public float Hour => _time.IngameTimeData.TimeOfDayInSeconds.Value / SecondsInHour;

        // Счёт с единицы
        public int Day => _time.IngameTimeData.Day.Value;

        // Сколько суток прошло с начала партии, с долями
        public float DaysPassed => Day - 1 + Hour / HoursInDay;

        // Час попадает в промежуток, который может перейти через полночь
        public bool IsBetween(float from, float to) => from <= to ? Hour >= from && Hour < to : Hour >= from || Hour < to;
    }
}
