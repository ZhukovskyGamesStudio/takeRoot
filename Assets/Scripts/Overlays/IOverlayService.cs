public interface IOverlayService : IService {
    public OverlayType Current { get; }
    public void ChangeOverlayTo(OverlayType type);
}
