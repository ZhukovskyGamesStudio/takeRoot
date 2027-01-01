using System;

namespace Survival {
    // Чем место вредит поселенцу. Растениям опасен холод, роботам жара и ржавчина
    public enum Harm {
        Cold,
        Heat,
        Rust
    }

    public interface IHealthService : IService {
        // 0…1: с 0.25 предупреждение, с 0.6 тает здоровье
        float GetExposure(AI.Settler settler, Harm harm);

        // Прибавить вред со стороны: облили водой, окунули в «студень»
        void AddExposure(AI.Settler settler, Harm harm, float amount);

        // Снять здоровье. Если оно кончилось, поселенец погибает по этой причине
        void Damage(AI.Settler settler, float hp, AI.DeathCause cause);

        // Поселенец перешёл порог предупреждения или опасности
        event Action<AI.Settler, Harm, bool> Worsened;
    }
}
