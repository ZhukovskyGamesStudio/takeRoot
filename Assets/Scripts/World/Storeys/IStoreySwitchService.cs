using UniRx;

public interface IStoreySwitchService : IService {
    // Есть ли на карте хоть один дом выше одного этажа или с подвалом
    bool CanSwitch { get; }
    // Счёт с нуля, подвал −1
    IReadOnlyReactiveProperty<int> Storey { get; }

    // На этаж выше, с последнего в подвал, а оттуда обратно на первый
    void Switch();
}
