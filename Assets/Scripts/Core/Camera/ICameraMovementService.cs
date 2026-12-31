using UniRx;
using UnityEngine;

public interface ICameraMovementService : IService {
    Vector2 Position { get; }

    // Камера отдалена настолько, что смотрят уже на улицу, а не на поселенцев
    IReadOnlyReactiveProperty<bool> IsFar { get; }

    // Какой этаж показан, счёт с нуля
    IReadOnlyReactiveProperty<int> Storey { get; }

    void ShowStorey(int storey);

    // Этаж выбирается сам: по тому, где эта точка
    void CenterOn(Vector2 position);
}
