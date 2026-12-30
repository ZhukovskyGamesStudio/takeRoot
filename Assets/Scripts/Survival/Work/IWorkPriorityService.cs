using System;

namespace Survival {
    public interface IWorkPriorityService : IService {
        // 0 — не делает, 1 — в последнюю очередь, 4 — раньше всего
        int Get(AI.Settler settler, WorkType work);
        void Set(AI.Settler settler, WorkType work, int priority);
        event Action Changed;
    }

    // Столбцы таблицы работ
    public enum WorkType {
        Orders,
        Repair,
        Utilities,
        Research,
        Craft,
        Farm,
        Build,
        Haul,
        Care
    }
}
