using System;
using System.Collections.Generic;

namespace Survival {
    // Каркас: целей ещё нет
    public class GoalService : IGoalService {
        public IReadOnlyList<Goal> Current { get; } = new List<Goal>();
        public event Action Changed;
        public event Action<Goal> Completed;
    }
}
