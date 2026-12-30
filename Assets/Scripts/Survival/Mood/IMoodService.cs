using System;
using System.Collections.Generic;

namespace Survival {
    public interface IMoodService : IService {
        // 0…100
        float GetMood(AI.Settler settler);
        IReadOnlyList<Thought> GetThoughts(AI.Settler settler);

        void AddSource(IThoughtSource source);

        // Событие, которое помнится несколько игровых часов. Тот же ключ обновляет срок, а не складывается
        void Remember(AI.Settler settler, string key, float value, float hours);

        // Множитель скорости работы и ходьбы от настроения и самочувствия
        float GetWorkSpeed(AI.Settler settler);

        // Ещё одна причина работать быстрее или медленнее: 1 — никак не влияет
        void AddSpeedFactor(Func<AI.Settler, float> factor);

        // Срыв, вдохновение или возврат в обычное состояние
        event Action<AI.Settler, AI.SettlerCondition> ConditionChanged;
    }
}
