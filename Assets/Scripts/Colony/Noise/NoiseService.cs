using System;
using UnityEngine;

namespace Survival {
    public class NoiseService : INoiseService {
        private readonly INetworkService _network;

        public event Action<Noise> Made;

        public NoiseService(INetworkService network) {
            _network = network;
        }

        public void Make(Vector2Int cell, float loudness, AI.Settler maker = null) {
            if (_network.IsHost && loudness > 0f) {
                Made?.Invoke(new Noise { Cell = cell, Loudness = loudness, Maker = maker });
            }
        }
    }
}
