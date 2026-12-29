using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Кусок сети между двумя узлами, пока ещё неизвестно, с какой стороны придёт питание
    public class NetworkLink {
        public NetworkNode A, B;

        // От A к B
        public List<Vector2> Points;
        public bool IsOverhead, IsTrunk;

        // Лежит вдоль улицы, а не ведёт к дому
        public bool IsStreet;

        public float Length => CityCurve.GetLength(Points);

        public NetworkNode GetOther(NetworkNode node) => node == A ? B : A;
    }
}
