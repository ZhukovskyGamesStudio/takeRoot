using System;
using UnityEngine;

public interface IExplorationService : IService {
    // Игрок
    bool HasMyOrder(Vector2Int cell);
    void Order(Vector2Int cell);
    void Cancel(Vector2Int cell);
    void ShowHint(Vector2Int cell);
    void HideHint();

    // Хост
    bool TryAddOrder(Race race, Vector2Int cell);
    bool RemoveOrder(Race race, Vector2Int cell);
    ExploreOrder TakeOrder(AI.Settler settler);
    ExploreOrder GetOrderOf(AI.Settler settler);
    void LeaveOrder(AI.Settler settler);
    void FinishOrder(AI.Settler settler);

    // Отметки на карте у каждого игрока
    void ShowMark(Race race, Vector2Int cell);
    void HideMark(Race race, Vector2Int cell);

    // До клетки сейчас не дойти
    Action<Vector2Int> OnOrderRefused { get; set; }
    void RefuseOrder(Race race, Vector2Int cell);
}
