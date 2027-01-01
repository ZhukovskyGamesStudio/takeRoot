using System;

namespace Survival {
    // Цель вместе с тем, как её измерить
    public class GoalPlan {
        private readonly Func<int> _getProgress, _getTarget;
        private Func<bool> _isOpen = () => true;

        public Goal Goal { get; }

        // Её уже можно показать
        public bool IsOpen => _isOpen();

        // Выполненное потом не отнимается, если кулер опустел
        public bool IsDone { get; private set; }

        // До этого времени выполненная цель ещё стоит на экране с отметкой
        public float HideTime { get; set; }

        public GoalPlan(Race race, string title, Func<int> getProgress, Func<int> getTarget) {
            Goal = new Goal { Race = race, Title = title };
            _getProgress = getProgress;
            _getTarget = getTarget;
        }

        public GoalPlan(Race race, string title, Func<bool> isDone) : this(race, title, () => isDone() ? 1 : 0, () => 1) { }

        public GoalPlan OpenWhen(Func<bool> isOpen) {
            _isOpen = isOpen;
            return this;
        }

        // true, если счёт сдвинулся
        public bool Measure() {
            int target = Math.Max(1, _getTarget()), progress = Math.Min(_getProgress(), target);
            bool hasChanged = progress != Goal.Progress || target != Goal.Target;
            Goal.Progress = progress;
            Goal.Target = target;
            IsDone = Goal.IsDone;
            return hasChanged;
        }
    }
}
