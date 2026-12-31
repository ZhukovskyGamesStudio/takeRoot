public interface IOverlayService : IService {
    public OverlayType Current { get; }
    public void ChangeOverlayTo(OverlayType type);

    // Линза системы, которая появилась позже этого сервиса
    public void AddLens(OverlayType type, ILens lens);
}
