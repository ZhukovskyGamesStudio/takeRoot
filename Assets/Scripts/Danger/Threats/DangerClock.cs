namespace Survival {
    // Игровые часы для распорядка зверей и толп
    public class DangerClock {
        private const float HoursInDay = 24f;

        private readonly IIngameTimeService _time;
        private readonly float _daySeconds;

        public DangerClock(IIngameTimeService time, IConfigsProvider configs) {
            _time = time;
            _daySeconds = configs.Get<IngameTimeConfig>().IngameDayInMinutes * 60f;
        }

        // Счёт с единицы
        public int Day => _time.IngameTimeData.Day.Value;
        public float Hour => _time.IngameTimeData.TimeOfDayInSeconds.Value / _daySeconds * HoursInDay;

        // Часы с начала партии
        public float Now => (Day - 1) * HoursInDay + Hour;
        public float ToHours(float seconds) => seconds / _daySeconds * HoursInDay;
    }
}
