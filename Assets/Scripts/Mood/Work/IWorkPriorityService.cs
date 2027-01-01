using System;
using System.Collections.Generic;
using AI.Node;

namespace Survival {
    public interface IWorkPriorityService : IService {
        // 0 — не делает, 1 — в последнюю очередь, 4 — раньше всего
        int Get(AI.Settler settler, WorkType work);
        void Set(AI.Settler settler, WorkType work, int priority);
        event Action Changed;

        // Растёт с каждым изменением: поселенцу дешевле сравнить число, чем пересобирать порядок дел
        int Version { get; }

        // Новое дело для всех поселенцев, одной строкой при регистрации своего сервиса:
        // work.AddWork(WorkType.Repair, s => new Job_Repair(s), s => release(s));
        // isUrgent — беда уже случилась, и дело идёт раньше приказов
        // create — узел дерева: Failure, пока делать нечего, Running, пока занят. cancel освобождает всё занятое, когда дело прервали
        // hasOrder — ждёт ли приказ игрока именно его: ради этого бросают бесконечную работу у станка
        void AddWork(WorkType work, Func<AI.Settler, BTNode> create, Action<AI.Settler> cancel = null, Func<bool> isUrgent = null, Func<AI.Settler, bool> hasOrder = null);
        IReadOnlyList<ExtraWork> ExtraWorks { get; }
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
        Care,
        Clean
    }

    // Дело, которое добавила другая система
    public class ExtraWork {
        public WorkType Type;
        public Func<AI.Settler, BTNode> Create;
        public Action<AI.Settler> Cancel;
        public Func<bool> IsUrgent;
        public Func<AI.Settler, bool> HasOrder;
    }
}
