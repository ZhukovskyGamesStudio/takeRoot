namespace Survival {
    // Опасное место стартовой клетки: медведь, занявший магазин
    public interface IDenService : IService {
        // null, если берлоги на этой карте нет
        Room Den { get; }
        bool IsCleared { get; }
    }
}
