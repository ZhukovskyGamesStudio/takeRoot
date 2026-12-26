using UniRx;
using UnityEngine;

public interface ICameraMovementService : IService {
    Vector2 Position { get; }

    // Камера отдалена настолько, что смотрят уже на улицу, а не на поселенцев
    IReadOnlyReactiveProperty<bool> IsFar { get; }

    // Камера смотрит на второй этаж, первый виден под ним
    IReadOnlyReactiveProperty<bool> IsUpperStorey { get; }

    void ShowStorey(bool isUpper);

    // Этаж выбирается сам: по тому, где эта точка
    void CenterOn(Vector2 position);
}
