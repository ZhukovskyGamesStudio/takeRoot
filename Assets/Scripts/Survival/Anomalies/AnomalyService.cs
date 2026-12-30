using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Каркас: аномалий нет
    public class AnomalyService : IAnomalyService {
        public IReadOnlyList<Anomaly> Anomalies { get; } = new List<Anomaly>();
        public Anomaly Get(Vector2Int cell) => null;
    }
}
