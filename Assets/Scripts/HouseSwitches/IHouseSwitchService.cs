using System;
using UnityEngine;

public interface IHouseSwitchService : IService {
    // Игрок. Повторный приказ на тот же автомат или кран отменяет первый
    bool IsOrdered(IHouseSwitch target);
    void Order(IHouseSwitch target);

    // Приказ без игрока: авария, которую чинят сами. false, если дойти некому
    bool TryOrder(IHouseSwitch target, Race race);
    bool CanReach(IHouseSwitch target, Race race);

    // Туда сейчас не дойти
    event Action<Vector2Int> OnOrderRefused;

    // Поселенцы
    SwitchOrder TakeOrder(AI.Settler settler);
    SwitchOrder GetOrderOf(AI.Settler settler);
    void LeaveOrder(AI.Settler settler);
    void SwitchNext(SwitchOrder order);
}
