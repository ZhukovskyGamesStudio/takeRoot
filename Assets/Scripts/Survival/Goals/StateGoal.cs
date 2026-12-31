using System;
using UnityEngine;

namespace Survival {
    // Цель, которую рождает положение дел: появляется вместе с бедой или находкой и уходит вместе с ней.
    // Награды и сообщения о выполнении у неё нет: игрок и так видит, что стало лучше
    public class StateGoal {
        private readonly Func<StateGoal, bool> _look;

        public Goal Goal { get; }

        // В проверке это ещё прошлый ответ: по нему порог сдвигают, чтобы цель не мигала на границе
        public bool IsOpen { get; private set; }

        public StateGoal(Race race, Func<StateGoal, bool> look) {
            _look = look;
            Goal = new Goal { Race = race, IsFromState = true };
            Goal.Steps.Add(new GoalStep { Target = 1 });
        }

        public void Refresh() {
            IsOpen = _look(this);
        }

        // Тексты уже переведены: в них числа и названия. Всегда true, чтобы проверка могла этим закончиться
        public bool Show(string title, string step, string hint, Vector2 place, int progress = 0, int target = 1) {
            Goal.Title = title;
            Goal.Hint = hint;
            Goal.Place = place;
            Goal.Steps[0].Title = step;
            Goal.Steps[0].Progress = progress;
            Goal.Steps[0].Target = target;
            return true;
        }
    }
}
