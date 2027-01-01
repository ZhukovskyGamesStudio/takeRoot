using UniRx;

public interface ITimeScaleService : IService
{
    public GameSpeedType GetTimeScale(Race race);
    public void SetTimeScaleOnly(GameSpeedType type, Race race);
    public void SetTimeScale(GameSpeedType type, Race race);

    // Открыт вопрос игрокам: время стоит, а выбранная в это время скорость пойдёт в дело после ответа
    // isPauseKept — после остановки вернётся и пауза, если игра на ней стояла
    public void Hold(bool isPauseKept = false);
    public void Release();
    public ReactiveProperty<bool> IsReadyForPause { get; set; }
    public void SetReadyToPause();
    public void SetTimeMachine(TimeMachine timeMachine);
    public TimeMachine GetTimeMachine(Race race);
}
