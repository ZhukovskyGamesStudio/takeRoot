using System;

namespace Survival {
    // Каркас: все делают всё в прежнем порядке
    public class WorkPriorityService : IWorkPriorityService {
        private const int Default = 2;

        public event Action Changed;

        public int Get(AI.Settler settler, WorkType work) => Default;

        public void Set(AI.Settler settler, WorkType work, int priority) {
            Changed?.Invoke();
        }
    }
}
