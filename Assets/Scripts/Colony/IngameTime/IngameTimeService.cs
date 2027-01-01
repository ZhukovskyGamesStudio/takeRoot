using UnityEngine;

public class IngameTimeService : IIngameTimeService, IUpdatable {
    // Часы идут у каждого игрока сами, а хост время от времени их сверяет. Небольшую разницу второй игрок нагоняет
    // понемногу, чтобы время у него не прыгало и не шло назад
    private const string TimeKey = "time";
    private const float SyncInterval = 1f, LargestLag = 10f, CatchUpShare = 0.5f;

    private readonly IUpdateService _updateService;
    private readonly IPlayerService _player;
    private readonly ISharingService _sharing;
    private float _timeToSync, _lag;
    private IngameTimeConfig _config;

    public IngameTimeService(IConfigsProvider configsProvider, IUpdateService updateService, IPlayerService player, ISharingService sharing) {
        _config = configsProvider.Get<IngameTimeConfig>();
        _updateService = updateService;
        _player = player;
        _sharing = sharing;
        // Вернувшемуся часы нужны раньше погоды: она начинается с того, сколько сейчас времени
        _sharing.CatchUp(TimeKey, WriteTime, reader => Follow(reader.ReadInt32(), reader.ReadSingle()));
        InitTimeData();
        _updateService.Register(this);
    }

    public void SetTime(int day, float timeOfDayInSeconds) {
        IngameTimeData.Day.Value = day;
        IngameTimeData.TimeOfDayInSeconds.Value = timeOfDayInSeconds;
        // Часы перевели: второму игроку ждать сверки незачем
        _timeToSync = 0f;
        _lag = 0f;
    }

    private void InitTimeData() {
        IngameTimeData = new IngameTimeData();
        IngameTimeData.Day.Value = 1;
        IngameTimeData.CurrentDayPartType.Value = DayPartType.Daytime;
        IngameTimeData.TimeOfDayInSeconds.Value = _config.IngameDayInMinutes * 60 * _config.DaytimeStartPercent;
        IngameTimeData.TimeLeftToChange.Value = _config.IngameDayInMinutes * 60 * _config.DaytimePercent;
    }

    public void Update() {
        IngameTimeData.TimeOfDayInSeconds.Value += Time.deltaTime + TakeLag();
        if(IngameTimeData.TimeOfDayInSeconds.Value >= _config.IngameDayInMinutes * 60) {
            IngameTimeData.TimeOfDayInSeconds.Value = 0;
            IngameTimeData.Day.Value++;
        }
        IngameTimeData.CurrentDayPartType.Value = IsNowDaytime ? DayPartType.Daytime : DayPartType.Nighttime;
        IngameTimeData.TimeLeftToChange.Value = SecondsLeftToChangeDayPart();
        SyncTime();
    }

    private void SyncTime() {
        _timeToSync -= Time.unscaledDeltaTime;
        if (_timeToSync > 0f || !_player.IsHost) {
            return;
        }

        _timeToSync = SyncInterval;
        _sharing.Tell(TimeKey, WriteTime);
    }

    private void WriteTime(SharedWriter writer) {
        writer.Write(IngameTimeData.Day.Value);
        writer.Write(IngameTimeData.TimeOfDayInSeconds.Value);
    }

    private void Follow(int day, float timeOfDayInSeconds) {
        _lag = (day - IngameTimeData.Day.Value) * _config.IngameDayInMinutes * 60 + timeOfDayInSeconds - IngameTimeData.TimeOfDayInSeconds.Value;
        if (Mathf.Abs(_lag) > LargestLag) {
            SetTime(day, timeOfDayInSeconds);
        }
    }

    private float TakeLag() {
        float taken = Mathf.Clamp(_lag, -Time.deltaTime * CatchUpShare, Time.deltaTime * CatchUpShare);
        _lag -= taken;
        return taken;
    }

    private bool IsNowDaytime => IngameTimeData.TimeOfDayInSeconds.Value >= DaytimeStartInSeconds &&
                                 IngameTimeData.TimeOfDayInSeconds.Value < DaytimeEndInSeconds;

    private float SecondsLeftToChangeDayPart() {
        if (IsNowDaytime) {
            return DaytimeEndInSeconds - IngameTimeData.TimeOfDayInSeconds.Value;
        }

        if (IngameTimeData.TimeOfDayInSeconds.Value < DaytimeStartInSeconds) {
            return DaytimeStartInSeconds - IngameTimeData.TimeOfDayInSeconds.Value;
        }

        return _config.IngameDayInMinutes * 60 - IngameTimeData.TimeOfDayInSeconds.Value + DaytimeStartInSeconds;
    }

    private float DaytimeEndInSeconds => (_config.DaytimeStartPercent + _config.DaytimePercent) * _config.IngameDayInMinutes * 60;

    private float DaytimeStartInSeconds => _config.DaytimeStartPercent * _config.IngameDayInMinutes * 60;

    public void Dispose() {
        _updateService.Unregister(this);
    }

    public IngameTimeData IngameTimeData { get; set; }
}