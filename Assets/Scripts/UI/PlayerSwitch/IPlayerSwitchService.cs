public interface IPlayerSwitchService : IService {
    bool CanSwitch { get; }
    Race NextRace { get; }
    void Switch();

    // Второй игрок возвращается, и чужая раса снова его
    void ReturnToOwn();
}
