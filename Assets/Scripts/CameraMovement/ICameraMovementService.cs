using UnityEngine;

public interface ICameraMovementService : IService {
    Vector2 Position { get; }
    void CenterOn(Vector2 position);
}