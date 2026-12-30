using System;
using System.Collections.Generic;
using LevelGeneration;

namespace Survival {
    // Городские станции останавливаются одна за другой
    public interface ICityDecayService : IService {
        bool IsRunning(NetworkKind kind);

        // Что сломается следующим и через сколько игровых часов
        IReadOnlyList<CityDecayStep> Upcoming { get; }
        event Action<CityDecayStep> Happened;
    }

    public class CityDecayStep {
        public NetworkKind Kind;

        // Перебой, после которого сеть вернётся, или конец навсегда
        public bool IsOutage;
        public float HoursLeft;
    }
}
