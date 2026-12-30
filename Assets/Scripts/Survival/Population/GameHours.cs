namespace Survival {
    // Игровые часы с начала партии. Перемотка времени их двигает, пауза нет
    public class GameHours {
        private const float HoursInDay = 24f;

        private readonly IngameTimeData _time;
        private readonly float _daySeconds;

        public int Day => _time.Day.Value;
        public float Now => (Day + _time.TimeOfDayInSeconds.Value / _daySeconds) * HoursInDay;

        public GameHours(IIngameTimeService time, IConfigsProvider configs) {
            _time = time.IngameTimeData;
            _daySeconds = configs.IngameTimeConfig.IngameDayInMinutes * 60f;
        }
    }
}
