using UnityEngine;

namespace Survival {
    // Почему в комнате такая температура или влажность
    public struct ClimateReason {
        public string Key;

        // На сколько градусов (или процентов влажности) это тянет комнату
        public float Degrees;

        // Где это, если это место одно
        public Vector2Int? Cell;
    }
}
