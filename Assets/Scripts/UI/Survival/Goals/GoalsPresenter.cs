using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace Survival {
    public class GoalsPresenter : TimedPresenter {
        private const float Interval = 0.5f;

        private readonly GoalsView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IGoalService _goals;
        private readonly INetworkService _network;
        private bool _isOpen = true;

        public GoalsPresenter(GoalsView view, SurvivalUiConfig config, IGoalService goals, INetworkService network, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _goals = goals;
            _network = network;
            _view.Init(Toggle);
            _goals.Changed += RefreshNow;
            network.MyRace.Subscribe(_ => RefreshNow()).AddTo(Subscriptions);
        }

        public override void Dispose() {
            _goals.Changed -= RefreshNow;
            base.Dispose();
        }

        private void Toggle() {
            _isOpen = !_isOpen;
            RefreshNow();
        }

        // Шаги набирают счёт и без события
        protected override void Refresh() {
            Race race = _network.MyRace.Value;
            List<Goal> goals = _goals.Current.Where(g => g.Race is Race.None or Race.Both || g.Race == race).ToList();
            _view.gameObject.SetActive(goals.Count > 0);
            _view.SetGoals(Localization.Get("Цели: {0}", goals.Count), _isOpen, _isOpen ? goals.Select(GetData).ToList() : new List<GoalData>());
        }

        private GoalData GetData(Goal goal) {
            bool isSingle = goal.Steps.Count == 1;
            return new GoalData {
                RaceIcon = goal.Race is Race.Plants or Race.Robots ? _config.GetRaceIcon(goal.Race) : null,
                Title = isSingle ? goal.Title + GetCount(goal.Steps[0]) : goal.Title.ToString(),
                Steps = isSingle ? new List<GoalStepData>() : goal.Steps.Select(GetStep).ToList()
            };
        }

        private static GoalStepData GetStep(GoalStep step) {
            return new GoalStepData { Text = step.Title + GetCount(step), IsDone = step.IsDone };
        }

        private static string GetCount(GoalStep step) => step.Target > 1 ? $" {Mathf.Min(step.Progress, step.Target)}/{step.Target}" : string.Empty;
    }
}
