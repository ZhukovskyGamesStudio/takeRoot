using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public interface IAnomalyService : IService {
        IReadOnlyList<Anomaly> Anomalies { get; }

        // null, если клетка чистая
        Anomaly Get(Vector2Int cell);

        // Кто-то из поселенцев впервые заметил
        event Action<Anomaly> Discovered;
        string GetName(AnomalyType type);
        string GetDescription(AnomalyType type);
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

        // Поселенцы обходят только известные
        public bool IsKnown;

        // Круг на земле под нашей камерой сплюснут, и действует он ровно там, где нарисован
        public const float Flatness = 1.45f;

        // Доля радиуса: 0 — середина, 1 — край
        public float GetDepth(Vector2 point) => new Vector2(point.x - Center.x, (point.y - Center.y) * Flatness).magnitude / Radius;
        public bool Contains(Vector2 point) => GetDepth(point) <= 1f;
    }
}
