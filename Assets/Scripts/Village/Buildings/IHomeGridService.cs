using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Ток и вода для построек поселенцев: к какому дому они подключены и есть ли в нём что брать
    public interface IHomeGridService : IService {
        // Дом, внутри которого клетка, а на улице — ближайший, до которого дотянется провод. Без дома null
        PlacedHouse FindHouse(Vector2Int cell);

        bool HasPower(Vector2Int cell);

        // Генератор или бак в этой клетке начал или перестал питать свой дом
        void SetOwnSource(Vector2Int cell, NetworkKind kind, object source, bool isOn);

        // Сколько тока берут постройки дома и заряжающиеся в нём роботы
        float GetLoad(PlacedHouse house);
    }
}
