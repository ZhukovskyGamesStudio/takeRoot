using System;

namespace Survival {
    public interface IWoundService : IService {
        // 0…1, единица — смерть
        float GetSeverity(AI.Settler settler);
        bool IsWounded(AI.Settler settler);

        // cause — русский текст мысли, он же ключ перевода
        void Wound(AI.Settler settler, float severity, string cause);

        // Раненые хромают
        float GetSpeed(AI.Settler settler);
        event Action<AI.Settler, string> Wounded;
    }
}
