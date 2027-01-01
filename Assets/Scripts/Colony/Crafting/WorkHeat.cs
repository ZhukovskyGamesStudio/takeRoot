using UnityEngine;

namespace Survival {
    // Станок греет комнату, пока за ним работают: роботам это мешает, растениям на руку
    public class WorkHeat : MonoBehaviour, IClimateSource {
        private const float HeatOfWork = 2f, CoolingTime = 8f;

        private float _lastWorkTime = float.NegativeInfinity;

        // Запоминается: станок могут разобрать, пока климат ещё помнит о нём
        public Vector2Int Cell { get; private set; }
        public float Heat => Time.time - _lastWorkTime < CoolingTime ? HeatOfWork : 0f;
        public float Moisture => 0f;
        public float Light => 0f;

        public static void Mark(Component station) {
            if (!station.TryGetComponent(out WorkHeat heat)) {
                heat = station.gameObject.AddComponent<WorkHeat>();
            }

            heat._lastWorkTime = Time.time;
        }

        private void OnEnable() {
            Cell = Vector2Int.RoundToInt(transform.position);
            ActiveObjects<IClimateSource>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<IClimateSource>.Remove(this);
        }
    }
}
