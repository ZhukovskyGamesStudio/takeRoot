using UniRx;

public interface ITimeScaleService : IService
{
    public GameSpeedType GetTimeScale(Race race);
    public void SetTimeScaleOnly(GameSpeedType type, Race race);
    public void SetTimeScale(GameSpeedType type, Race race);

    // Открыт вопрос игрокам: время стоит, а выбранная в это время скорость пойдёт в дело после ответа
    public void Hold();
    public void Release();
    public ReactiveProperty<bool> IsReadyForPause { get; set; }
    public void SetReadyToPause();
    public void SetTimeMachine(TimeMachine timeMachine);
    public TimeMachine GetTimeMachine(Race race);
}
