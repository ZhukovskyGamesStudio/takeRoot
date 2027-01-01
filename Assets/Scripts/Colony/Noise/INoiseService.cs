using System;
using UnityEngine;

namespace Survival {
    // Шум, на который приходят медведь и люди. Считает и рассылает хост
    public interface INoiseService : IService {
        event Action<Noise> Made;

        // loudness — за сколько клеток это слышно: обыск около 8, разборка 16, выломанная дверь 30
        void Make(Vector2Int cell, float loudness, AI.Settler maker = null);
    }

    public class Noise {
        public Vector2Int Cell;
        public float Loudness;

        // Кто шумел, null — никто из поселенцев
        public AI.Settler Maker;
    }
}
