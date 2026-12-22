using UnityEngine;

public class PhysicsService : IPhysicsService {
    public T Raycast<T>(Vector2 worldPosition, Vector2 direction) where T : class {
        // Под курсором может лежать несколько объектов: берём верхний из подходящих
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(worldPosition, direction)) {
            if (hit.collider.TryGetComponent(out T obj)) {
                return obj;
            }
        }

        return null;
    }
}