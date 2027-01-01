using System;
using System.Collections.Generic;
using UnityEngine;

public class PhysicsService : IPhysicsService {
    public T Raycast<T>(Vector2 worldPosition, Vector2 direction, Func<T, bool> isSuitable = null) where T : class {
        // Под курсором может лежать несколько объектов: берём верхний из подходящих, а ковёр и шторы — если больше ничего нет
        T backdrop = null;
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(worldPosition, direction)) {
            if (hit.collider.TryGetComponent(out T obj) && (isSuitable == null || isSuitable(obj))) {
                if (!hit.collider.TryGetComponent(out Survival.LootContainer container) || !container.IsBackdrop) {
                    return obj;
                }

                backdrop ??= obj;
            }
        }

        return backdrop;
    }

    public List<T> OverlapArea<T>(Rect area) where T : class {
        List<T> found = new();
        foreach (Collider2D collider in Physics2D.OverlapAreaAll(area.min, area.max)) {
            if (collider.TryGetComponent(out T obj) && !found.Contains(obj)) {
                found.Add(obj);
            }
        }

        return found;
    }
}
