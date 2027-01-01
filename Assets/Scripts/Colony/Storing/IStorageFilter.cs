// Склад, который берёт не всё подряд
public interface IStorageFilter {
    bool Accepts(ResourceType type);
}
