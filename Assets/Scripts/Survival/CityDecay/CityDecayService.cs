using System;
using System.Collections.Generic;
using LevelGeneration;

namespace Survival {
    // Каркас: город работает вечно
    public class CityDecayService : ICityDecayService {
        public IReadOnlyList<CityDecayStep> Upcoming { get; } = new List<CityDecayStep>();
        public event Action<CityDecayStep> Happened;

        public bool IsRunning(NetworkKind kind) => true;
    }
}
