using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public interface IAnomalyService : IService {
        IReadOnlyList<Anomaly> Anomalies { get; }

        // null, если клетка чистая
        Anomaly Get(Vector2Int cell);
    }

    public enum AnomalyType {
        // Жарка: греет и обжигает
        Scorcher,

        // Студень: холод и сырость
        Jelly,

        // Электра: бьёт током, но заряжает роботов
        Electra,

        // Зыбь: замедляет время
        Ripple
    }

    public class Anomaly {
        public AnomalyType Type;
        public Vector2Int Center;
        public float Radius;
    }
}
