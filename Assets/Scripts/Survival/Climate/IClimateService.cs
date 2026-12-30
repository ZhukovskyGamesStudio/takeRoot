using System;
using UnityEngine;

namespace Survival {
    public interface IClimateService : IService {
        // Градусы Цельсия
        float GetTemperature(Vector2Int cell);

        // Проценты, 0…100
        float GetHumidity(Vector2Int cell);

        // Сколько света получает растение, 0…1
        float GetLight(Vector2Int cell);

        float GetTemperature(Room room);
        float GetHumidity(Room room);

        // Изменился проём, окно или батарея: пересчитать связи комнат у этой клетки
        void Invalidate(Vector2Int cell);

        // Игрок утеплил или занавесил. 0 — как построено, 1 — почти не пропускает тепло
        void SetInsulation(Vector2Int cell, float insulation);

        event Action Updated;
    }
}
