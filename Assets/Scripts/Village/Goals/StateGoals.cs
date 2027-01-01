using System.Collections.Generic;

namespace Survival {
    // Цели от положения дел, срочные первыми. За раз проверяется одна: полный круг выходит секунд за десять
    public class StateGoals {
        private readonly GoalsConfig _config;
        private readonly GameClock _time;
        private readonly List<StateGoal> _goals = new();
        private int _next;

        public StateGoals(GoalsConfig config, GameClock time, HomeGoals home, MapGoals map) {
            _config = config;
            _time = time;
            _goals.AddRange(home.Create());
            _goals.AddRange(map.Create());
        }

        public void Refresh() {
            // Раньше хватает обучающих целей
            if (_time.Day < _config.StateGoalsDay) {
                return;
            }

            _goals[_next].Refresh();
            _next = (_next + 1) % _goals.Count;
        }

        public void AddOpen(List<Goal> goals) {
            foreach (StateGoal goal in _goals) {
                if (goal.IsOpen) {
                    goals.Add(goal.Goal);
                }
            }
        }
    }
}
