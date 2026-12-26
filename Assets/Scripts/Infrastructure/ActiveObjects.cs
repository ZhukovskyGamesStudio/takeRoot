using System.Collections.Generic;

// Все включённые объекты типа. FindObjectsByType перебирает десятки тысяч компонентов сцены,
// поэтому каждый кадр им пользоваться нельзя: объекты сами записываются сюда в OnEnable и OnDisable
public static class ActiveObjects<T> where T : class {
    private static readonly List<T> Objects = new();

    public static IReadOnlyList<T> All => Objects;

    public static void Add(T obj) {
        if (!Objects.Contains(obj)) {
            Objects.Add(obj);
        }
    }

    public static void Remove(T obj) {
        Objects.Remove(obj);
    }
}
