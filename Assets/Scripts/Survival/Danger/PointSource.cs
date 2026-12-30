using UnityEngine;

namespace Survival {
    // Тепло, холод, влага или свет из одной клетки, у которых нет своего предмета в сцене
    public class PointSource : IClimateSource {
        public Vector2Int Cell { get; set; }
        public float Heat { get; set; }
        public float Moisture { get; set; }
        public float Light { get; set; }

        public void Enable() {
            ActiveObjects<IClimateSource>.Add(this);
        }

        public void Disable() {
            ActiveObjects<IClimateSource>.Remove(this);
        }
    }
}
