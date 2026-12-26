public interface IPlayerSwitchService : IService {
    bool CanSwitch { get; }
    Race NextRace { get; }
    void Switch();
}
