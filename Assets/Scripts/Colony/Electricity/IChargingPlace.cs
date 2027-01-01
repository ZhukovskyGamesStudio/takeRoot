using UnityEngine;

// Откуда роботы берут ток: батарея, динамо-машина или розетка в доме
public interface IChargingPlace {
    AI.Settler User { get; set; }
    Vector2 Position { get; }

    // В секунду
    float ChargeSpeed { get; }

    bool HasElectricity { get; }

    // Заряда хватит, чтобы ради него сюда идти
    bool IsWorthGoing { get; }

    // Раса уже видела это место
    bool IsKnownTo(Race race);
    bool TryGetReachablePlace(AI.Settler settler, out Vector3 position);
    void Connect(AI.Settler settler);
    void Disconnect();
    void Spend(float amount);
}

public static class ChargingPlaceExtensions {
    // Снесённая постройка в поле типа интерфейса сама null не становится
    public static bool Exists(this IChargingPlace place) => place as Object != null;
}
