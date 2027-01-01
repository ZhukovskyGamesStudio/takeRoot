using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public interface ICreatureService : IService {
        IReadOnlyList<Creature> Creatures { get; }

        // Дома, где сейчас чьё-то логово. Только у хоста
        IEnumerable<Room> Lairs { get; }

        // Только хост. road — дорога толпы, по ней существо пройдёт и исчезнет
        Creature Spawn(CreatureKind kind, Vector2Int cell, CrowdRoad road = null);
    }
}
