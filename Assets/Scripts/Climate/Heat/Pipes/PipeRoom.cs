using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Комната, через которую идёт вода
    public class PipeRoom {
        public Room Room;
        public List<Vector2Int> Pipes = new();

        // Столько часов подряд на морозе
        public float FrozenHours;

        // Трубы за чужой запертой дверью целы: ни согреть их, ни починить поселенцы не могут
        public bool IsReachable;
        public float HoursToCheck;
    }
}
