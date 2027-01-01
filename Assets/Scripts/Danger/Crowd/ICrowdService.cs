using System;

namespace Survival {
    // Обезумевшие взрослые — стихия: проходят, как непогода, и о них предупреждают заранее
    public interface ICrowdService : IService {
        // Сколько игровых часов до толпы. null — пока не ожидается
        float? HoursToCrowd { get; }
        bool IsPassing { get; }

        // Толпа прошла. true — никого не ранила
        event Action<bool> Passed;

        // Для отладки и съёмки
        void Summon();
    }
}
