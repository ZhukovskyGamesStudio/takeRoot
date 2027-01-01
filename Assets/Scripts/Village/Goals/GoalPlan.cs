using System;
using System.Collections.Generic;

namespace Survival {
    // Цель вместе с тем, как её измерить
    public class GoalPlan {
        private readonly List<(GoalStep step, Func<int> getProgress, Func<int> getTarget)> _measures = new();
        private Func<bool> _isOpen = () => true;

        public Goal Goal { get; }

        // Её уже можно показать
        public bool IsOpen => _isOpen();

        // Все шаги сошлись разом. Выполненное потом не отнимается, если кулер опустел
        public bool IsDone { get; private set; }

        public GoalPlan(Race race, string title) {
            Goal = new Goal { Race = race, Title = title };
        }

        public GoalPlan Step(string title, Func<int> getProgress, Func<int> getTarget) {
            GoalStep step = new() { Title = title, Target = 1 };
            Goal.Steps.Add(step);
            _measures.Add((step, getProgress, getTarget));
            return this;
        }

        public GoalPlan Step(string title, Func<bool> isDone) => Step(title, () => isDone() ? 1 : 0, () => 1);

        // Цель из одного шага: счёт стоит прямо в её строке
        public GoalPlan Count(Func<int> getProgress, Func<int> getTarget) => Step(null, getProgress, getTarget);

        public GoalPlan Count(Func<bool> isDone) => Step(null, isDone);

        public GoalPlan OpenWhen(Func<bool> isOpen) {
            _isOpen = isOpen;
            return this;
        }

        // true, если хоть что-то сдвинулось
        public bool Measure() {
            bool hasChanged = false, isDone = true;
            foreach ((GoalStep step, Func<int> getProgress, Func<int> getTarget) in _measures) {
                int target = Math.Max(1, getTarget()), progress = Math.Min(getProgress(), target);
                hasChanged |= progress != step.Progress || target != step.Target;
                step.Progress = progress;
                step.Target = target;
                isDone &= step.IsDone;
            }

            IsDone |= isDone;
            return hasChanged;
        }
    }
}
