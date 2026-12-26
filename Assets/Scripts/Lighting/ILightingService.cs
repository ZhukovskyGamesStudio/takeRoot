using UniRx;

public interface ILightingService : IService {
    // Днём 1, ночью меньше
    IReadOnlyReactiveProperty<float> SkyBrightness { get; }
}
