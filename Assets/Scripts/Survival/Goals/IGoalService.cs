using System;
using System.Collections.Generic;

namespace Survival {
    public interface IGoalService : IService {
        // Текущие цели, важные первыми
        IReadOnlyList<Goal> Current { get; }
        event Action Changed;
        event Action<Goal> Completed;

        // Партия кончилась: true — победа. Играть дальше можно
        event Action<bool> Finished;
    }

    public class Goal {
        // Русский текст, он же ключ перевода
        public string Title;
        public string Hint;

        // None — общая цель обоих игроков
        public Race Race;
        public List<GoalStep> Steps = new();
    }

    public class GoalStep {
        public string Title;
        public int Progress, Target;
        public bool IsDone => Progress >= Target;
    }
}
