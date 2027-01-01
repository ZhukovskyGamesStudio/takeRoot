using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace Survival {
    public class GoalsPresenter : TimedPresenter {
        private const float Interval = 0.5f;

        // Больше не читают. Срочное от положения дел — первым, но места для остальных целей оно не съедает
        private const int MaxGoals = 4, MaxUrgent = 2;

        private readonly GoalsView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IGoalService _goals;
        private readonly INetworkService _network;
        private readonly ICameraMovementService _camera;
        private readonly GoalPing _ping;
        private bool _isOpen = true;

        public GoalsPresenter(GoalsView view, SurvivalUiConfig config, IGoalService goals, INetworkService network, ICameraMovementService camera, GoalPing ping, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _goals = goals;
            _network = network;
            _camera = camera;
            _ping = ping;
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

        private void ShowPlace(Vector2 place) {
            _camera.CenterOn(place);
            _ping.Show(place);
        }

        // Шаги набирают счёт и без события
        protected override void Refresh() {
            Race race = _network.MyRace.Value;
            List<Goal> goals = _goals.Current.Where(g => g.Race is Race.None or Race.Both || g.Race == race).ToList();
            List<Goal> urgent = goals.Where(g => g.IsFromState).Take(MaxUrgent).ToList();
            goals = urgent.Concat(goals.Where(g => !g.IsFromState)).Concat(goals.Where(g => g.IsFromState).Skip(MaxUrgent)).ToList();
            _view.gameObject.SetActive(goals.Count > 0);
            _view.SetGoals(Localization.Get("Цели: {0}", goals.Count), _isOpen, _isOpen ? goals.Take(MaxGoals).Select(GetData).ToList() : new List<GoalData>());
        }

        private GoalData GetData(Goal goal) {
            return new GoalData {
                RaceIcon = goal.Race is Race.Plants or Race.Robots ? _config.GetRaceIcon(goal.Race) : null,
                Title = Localization.Get(goal.Title),
                Hint = Localization.Get(goal.Hint) + (goal.Place == null ? string.Empty : "\n" + Localization.Get("Нажмите, чтобы увидеть место.")),
                Steps = goal.Steps.Select(GetStep).ToList(),
                OnClick = goal.Place is { } place ? () => ShowPlace(place) : null
            };
        }

        private static GoalStepData GetStep(GoalStep step) {
            string count = step.Target > 1 ? $" {Mathf.Min(step.Progress, step.Target)}/{step.Target}" : string.Empty;
            return new GoalStepData { Text = Localization.Get(step.Title) + count, IsDone = step.IsDone };
        }
    }
}
