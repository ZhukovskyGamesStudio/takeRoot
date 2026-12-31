using System;
using System.Collections.Generic;

namespace Survival {
    // Лопнувшие от мороза трубы. Пока течёт, в доме нет холодной воды, а в комнате сыро
    public interface IPipeLeakService : IService {
        IReadOnlyList<PipeLeak> Leaks { get; }

        // Для отладки и аномалий
        void Burst(Room room);

        event Action<PipeLeak> Appeared;
        event Action<PipeLeak> Repaired;
    }
}
