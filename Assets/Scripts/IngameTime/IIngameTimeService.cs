using UniRx;

public interface IIngameTimeService : IService {

    public IngameTimeData IngameTimeData { get; set; }

    public void SetTime(int day, float timeOfDayInSeconds);
    
}
