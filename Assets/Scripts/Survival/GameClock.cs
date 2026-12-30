namespace Survival {
    // Игровые часы с полуночи первого дня и перевод секунд в них
    public class GameClock : IService {
        private const float HoursInDay = 24f;

        private readonly IIngameTimeService _time;
        private readonly float _secondsInHour;

        public int Day => _time.IngameTimeData.Day.Value;
        public float Hours => (_time.IngameTimeData.Day.Value - 1) * HoursInDay + _time.IngameTimeData.TimeOfDayInSeconds.Value / _secondsInHour;

        public GameClock(IIngameTimeService time, IngameTimeConfig config) {
            _time = time;
            _secondsInHour = config.IngameDayInMinutes * 60f / HoursInDay;
        }

        public float ToHours(float seconds) => seconds / _secondsInHour;
    }
}
