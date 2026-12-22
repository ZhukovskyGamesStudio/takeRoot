using UnityEngine;

public interface ICameraMovementService : IService {
    void CenterOn(Vector2 position);
}