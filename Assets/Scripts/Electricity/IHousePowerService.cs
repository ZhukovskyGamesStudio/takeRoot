using System;
using LevelGeneration;
using UnityEngine;

public interface IHousePowerService : IService {
    // Игрок. Повторный приказ на тот же автомат отменяет первый
    bool IsOrdered(HousePower house, Circuits breaker);
    void Order(HousePower house, Circuits breaker);

    // До щитка сейчас не дойти
    event Action<Vector2Int> OnOrderRefused;

    // Поселенцы
    PanelOrder TakeOrder(AI.Settler settler);
    PanelOrder GetOrderOf(AI.Settler settler);
    void LeaveOrder(AI.Settler settler);
    void SwitchNext(PanelOrder order);
}
