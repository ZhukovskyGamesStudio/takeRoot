using System;
using UnityEngine;

namespace Survival {
    public interface IPopulationService : IService {
        // Живых. Предел задаёт конфиг: по 25 на расу
        int Count(Race race);
        bool HasRoomFor(Race race);

        AI.Settler Spawn(Subrace subrace, Vector2Int cell);
        AI.Settler Spawn(Subrace subrace, Vector2Int cell, SettlerOrigin origin);

        // Гость стоит у дома, но поселенцем становится, только когда его примут
        AI.Settler SpawnGuest(Subrace subrace, Vector2Int cell);
        void Accept(AI.Settler guest);
        event Action<AI.Settler> Arrived;
        event Action<AI.Settler> Died;

        // Имя, которого в партии ещё не было
        void GiveName(AI.Settler settler);

        // Зовёт сам поселенец
        void ReportDeath(AI.Settler settler, AI.DeathCause cause);

        // Сколько всего пришло таким путём и сколько погибло за партию
        int CountArrived(SettlerOrigin origin);
        int DeathsCount { get; }
    }
}
