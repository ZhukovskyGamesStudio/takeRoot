using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Комната, через которую идёт вода
    public class PipeRoom {
        public Room Room;
        public List<Vector2Int> Pipes = new();

        // Столько часов подряд на морозе
        public float FrozenHours;
    }
}
