using UnityEngine;

namespace Survival {
    // Гудящий робот греет комнату сильнее остальных. Тепло ходит вместе с ним и гаснет, когда его не стало
    public class HummingHeat : INamedClimateSource {
        private const float ExtraHeat = 2.5f;

        private readonly AI.Settler _settler;

        private bool IsAlive => _settler != null && _settler.IsReady && !_settler.Data.Dead;

        public string NameKey => "гудящий робот";
        public Vector2Int Cell => IsAlive ? _settler.PosOnGrid : default;
        public float Heat => IsAlive ? ExtraHeat : 0f;
        public float Moisture => 0f;
        public float Light => 0f;

        public HummingHeat(AI.Settler settler) {
            _settler = settler;
        }
    }
}
