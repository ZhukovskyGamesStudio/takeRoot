namespace Survival {
    // Игровые часы: сутки всегда делятся на 24 часа, сколько бы минут они ни длились
    public class GameClock : IService {
        public const float HoursInDay = 24f;

        private readonly IIngameTimeService _time;

        // Счёт с единицы
        public int Day => _time.IngameTimeData.Day.Value;
        public float Hour => _time.IngameTimeData.TimeOfDayInSeconds.Value / SecondsInHour;
        private float SecondsInHour { get; }

        // Часы с полуночи первого дня
        public float Hours => (Day - 1) * HoursInDay + Hour;
        public float DaysPassed => Hours / HoursInDay;

        public GameClock(IIngameTimeService time, IngameTimeConfig config) {
            _time = time;
            SecondsInHour = config.IngameDayInMinutes * 60f / HoursInDay;
        }

        public float ToHours(float seconds) => seconds / SecondsInHour;

        // Час попадает в промежуток, который может перейти через полночь
        public bool IsBetween(float from, float to) => from <= to ? Hour >= from && Hour < to : Hour >= from || Hour < to;
    }
}
