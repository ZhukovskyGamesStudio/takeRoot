using UnityEngine;

namespace Survival {
    // Одна клетка, за которую взялся поселенец
    public class CleaningTask {
        public Vector2Int Cell;

        // Где стоять: сама клетка, а если её заставили, то соседняя
        public Vector2Int Place;
        public bool IsOrdered;
    }
}
