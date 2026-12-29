using System;
using LevelGeneration;
using UniRx;

// Связь одного дома: оптика с улицы работает сама, а шкафу и роутерам нужен ещё и ток
public class HouseTelecom {
    private static readonly IObservable<bool> Always = Observable.Return(true);

    private readonly HouseElectricity _power;

    // Дошла ли до дома оптика
    public IReadOnlyReactiveProperty<bool> Street { get; }

    // Работает ли шкаф или коробка: есть оптика и ток, шкаф не выключен
    public IReadOnlyReactiveProperty<bool> IsWorking { get; }

    // passing — дошла и не отключена на вводе. power — null, если проводки в доме нет
    public HouseTelecom(IReadOnlyReactiveProperty<bool> street, IReadOnlyReactiveProperty<bool> passing, HouseElectricity power) {
        Street = street;
        _power = power;
        IsWorking = passing.CombineLatest(power?.Main.Watch(Circuits.Main) ?? Always, (isPassing, isPowered) => isPassing && isPowered).ToReadOnlyReactiveProperty();
    }

    public IReadOnlyReactiveProperty<bool> Watch(TelecomPart part, int storey, int flat) => part switch {
        TelecomPart.Inlet => Street,
        TelecomPart.Rooms => WatchRouter(storey, flat),
        _ => IsWorking
    };

    // Роутер включён в сеть своей квартиры
    public IReadOnlyReactiveProperty<bool> WatchRouter(int storey, int flat) {
        return IsWorking.CombineLatest(_power?.Get(storey, flat).Watch(Circuits.Main) ?? Always, (isWorking, isPowered) => isWorking && isPowered).ToReadOnlyReactiveProperty();
    }
}
