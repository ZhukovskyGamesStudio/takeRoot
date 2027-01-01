namespace Survival {
    // Что о настроении нужно знать самому поселенцу и его работе. Откуда оно берётся — в IMoodService
    public interface ISettlerSpirit : IService {
        // 0…100
        float GetMood(AI.Settler settler);

        // Множитель скорости работы и ходьбы от настроения и самочувствия
        float GetWorkSpeed(AI.Settler settler);
    }
}
