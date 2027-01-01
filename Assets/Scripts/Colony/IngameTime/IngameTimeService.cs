using UnityEngine;

public class IngameTimeService : IIngameTimeService, IUpdatable {
    // Часы идут у каждого игрока сами, а хост время от времени их сверяет
    private const float SyncInterval = 5f;

    private readonly IUpdateService _updateService;
    private readonly INetworkService _networkService;
    private float _timeToSync;
    private IngameTimeConfig _config;

    public IngameTimeService(IConfigsProvider configsProvider, IUpdateService updateService, INetworkService networkService) {
        _config = configsProvider.Get<IngameTimeConfig>();
        _updateService = updateService;
        _networkService = networkService;
        InitTimeData();
        _updateService.Register(this);
    }

    public void SetTime(int day, float timeOfDayInSeconds) {
        IngameTimeData.Day.Value = day;
        IngameTimeData.TimeOfDayInSeconds.Value = timeOfDayInSeconds;
    }

    private void InitTimeData() {
        IngameTimeData = new IngameTimeData();
        IngameTimeData.Day.Value = 1;
        IngameTimeData.CurrentDayPartType.Value = DayPartType.Daytime;
        IngameTimeData.TimeOfDayInSeconds.Value = _config.IngameDayInMinutes * 60 * _config.DaytimeStartPercent;
        IngameTimeData.TimeLeftToChange.Value = _config.IngameDayInMinutes * 60 * _config.DaytimePercent;
    }

    public void Update() {
        IngameTimeData.TimeOfDayInSeconds.Value += Time.deltaTime;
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
        NetworkDataHolder network = NetworkDataHolder.Instance;
        if (_timeToSync > 0f || !_networkService.IsHost || network == null || !network.IsSpawned) {
            return;
        }

        _timeToSync = SyncInterval;
        network.SetTimeOfDayClientRpc(IngameTimeData.Day.Value, IngameTimeData.TimeOfDayInSeconds.Value);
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