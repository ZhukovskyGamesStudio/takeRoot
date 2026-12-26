using UniRx;

public interface IStoreySwitchService : IService {
    // Есть ли на карте хоть один дом выше одного этажа
    bool CanSwitch { get; }
    // Счёт с нуля
    IReadOnlyReactiveProperty<int> Storey { get; }

    // На этаж выше, а с последнего обратно на первый
    void Switch();
}
