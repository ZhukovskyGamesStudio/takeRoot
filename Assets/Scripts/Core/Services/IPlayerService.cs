using UniRx;

// Кто сейчас играет на этом компьютере. Нижним частям кода сеть знать незачем
public interface IPlayerService : IService {
    bool IsHost { get; }
    ReactiveProperty<Race> MyRace { get; }
}
