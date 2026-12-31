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

        // Из чего сложилась эта скорость, обычное не попадает. Список очищается
        void GetSpeedReasons(AI.Settler settler, List<SpeedReason> reasons);

        // Ещё один источник причин работать быстрее или медленнее
        void AddSpeedSource(Action<AI.Settler, List<SpeedReason>> collect);

        // Срыв, вдохновение или возврат в обычное состояние
        event Action<AI.Settler, AI.SettlerCondition> ConditionChanged;
    }
}
