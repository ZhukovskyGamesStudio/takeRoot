using System;
using System.Collections.Generic;
using UnityEngine;

public interface IPhysicsService : IService {
    public T Raycast<T>(Vector2 worldPosition, Vector2 direction, Func<T, bool> isSuitable = null) where T : class;
    public List<T> OverlapArea<T>(Rect area) where T : class;
}