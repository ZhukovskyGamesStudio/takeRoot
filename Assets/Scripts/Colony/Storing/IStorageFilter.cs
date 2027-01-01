// Мебель нарочно для некоторых вещей: чужого не примет, что бы ни выбрал игрок, а своё к ней несут охотнее, чем в обычный ящик
public interface IStorageFilter {
    bool Accepts(ResourceType type);
    StoragePriority DefaultPriority { get; }
}
