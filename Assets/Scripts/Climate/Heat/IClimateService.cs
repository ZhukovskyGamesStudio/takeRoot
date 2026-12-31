using System;
using System.Collections.Generic;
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

        // Средний свет комнаты, 0…1
        float GetLight(Room room);

        // Что греет и холодит комнату, самое сильное первым. Список очищается
        void GetReasons(Room room, List<ClimateReason> reasons);

        // То же про влажность, в процентах
        void GetHumidityReasons(Room room, List<ClimateReason> reasons);

        // Изменился проём, окно или батарея: пересчитать связи комнат у этой клетки
        void Invalidate(Vector2Int cell);

        // Игрок утеплил или занавесил. 0 — как построено, 1 — почти не пропускает тепло. Действует на весь проём или окно, которому принадлежит клетка
        void SetInsulation(Vector2Int cell, float insulation);

        event Action Updated;
    }
}
