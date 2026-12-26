using UniRx;

public interface IStoreySwitchService : IService {
    // Есть ли на карте хоть один двухэтажный дом
    bool CanSwitch { get; }
    IReadOnlyReactiveProperty<bool> IsUpperShown { get; }

    void Switch();
}
