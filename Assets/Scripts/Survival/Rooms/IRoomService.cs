using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public interface IRoomService : IService {
        Room Outdoors { get; }

        // Все помещения, без улицы
        IReadOnlyList<Room> Rooms { get; }

        // Никогда не null: стены и проёмы относятся к ближайшей комнате, остальное к улице
        Room Get(Vector2Int cell);
    }
}
