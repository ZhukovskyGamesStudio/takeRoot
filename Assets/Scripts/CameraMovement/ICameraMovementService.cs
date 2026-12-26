using UniRx;
using UnityEngine;

public interface ICameraMovementService : IService {
    Vector2 Position { get; }

    // Камера отдалена настолько, что смотрят уже на улицу, а не на поселенцев
    IReadOnlyReactiveProperty<bool> IsFar { get; }

    void CenterOn(Vector2 position);
}
