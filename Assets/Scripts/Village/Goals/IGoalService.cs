using System;
using System.Collections.Generic;

namespace Survival {
    public interface IGoalService : IService {
        IReadOnlyList<Goal> Current { get; }
        event Action Changed;
        event Action<Goal> Completed;
    }

    public class Goal {
        public Phrase Title;

        // None — общая цель обоих игроков
        public Race Race;

        public List<GoalStep> Steps = new();
    }

    public class GoalStep {
        // null — шаг единственный, его название стоит в самой цели
        public Phrase Title;
        public int Progress, Target;
        public bool IsDone => Progress >= Target;
    }
}
