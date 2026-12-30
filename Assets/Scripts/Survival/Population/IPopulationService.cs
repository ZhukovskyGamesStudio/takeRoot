using System;
using UnityEngine;

namespace Survival {
    public interface IPopulationService : IService {
        // Живых. Предел задаёт конфиг: по 25 на расу
        int Count(Race race);
        bool HasRoomFor(Race race);

        AI.Settler Spawn(Subrace subrace, Vector2Int cell);
        event Action<AI.Settler> Arrived;
        event Action<AI.Settler> Died;
    }
}
