using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public class WorkTablePresenter : TimedPresenter {
        private const int MaxPriority = 4;
        private const float Interval = 0.5f;

        private readonly WorkTableView _view;
        private readonly SurvivalUiConfig _config;
        private readonly MoodConfig _moodConfig;
        private readonly Toggle _toggle;
        private readonly IWorkPriorityService _priorities;
        private readonly IMoodService _mood;
        private readonly ISettlersService _settlers;
        private readonly ISelectionService _selection;
        private readonly INetworkService _network;
        private readonly ICameraMovementService _camera;
        private readonly WorkType[] _works = (WorkType[])Enum.GetValues(typeof(WorkType));
        private List<AI.Settler> _shown = new();

        public WorkTablePresenter(WorkTableView view, SurvivalUiConfig config, MoodConfig moodConfig, Toggle toggle, IWorkPriorityService priorities, IMoodService mood, ISettlersService settlers, ISelectionService selection,
            INetworkService network, ICameraMovementService camera, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _moodConfig = moodConfig;
            _toggle = toggle;
            _priorities = priorities;
            _mood = mood;
            _settlers = settlers;
            _selection = selection;
            _network = network;
            _camera = camera;
            _view.Init(_works.Select(GetColumn).ToList(), ChangeAll, () => _toggle.isOn = false);
            _view.gameObject.SetActive(false);
            _toggle.interactable = true;
            _toggle.isOn = false;
            _toggle.onValueChanged.AddListener(SetOpen);
            _priorities.Changed += RefreshNow;
            network.MyRace.Skip(1).Subscribe(_ => _toggle.isOn = false).AddTo(Subscriptions);
        }

        private void SetOpen(bool isOn) {
            if (isOn && _selection.SelectedReactive.Value != null) {
                // Снятие выделения закрывает все панели и гасит их кнопки, поэтому кнопку зажигаем снова
                _selection.Unselect();
                _toggle.isOn = true;
                return;
            }

            _view.gameObject.SetActive(isOn);
            RefreshNow();
            if (isOn) {
                _view.ScrollToTop();
            }
        }

        public override void Dispose() {
            _priorities.Changed -= RefreshNow;
            base.Dispose();
        }

        protected override void Refresh() {
            if (!_view.gameObject.activeSelf) {
                return;
            }

            _shown = _settlers.MySettlers(_network.MyRace.Value).OrderBy(s => s.Data.names.Name).ToList();
            _view.SetRows(_shown.Select(GetRow).ToList(), Change, Select);
        }

        private WorkColumnData GetColumn(WorkType work) {
            string name = Localization.Get(work.GetNameKey());
            return new WorkColumnData { Icon = _config.GetIcon(work), Name = name, Hint = Localization.Get("{0}: клик меняет сразу у всех", name) };
        }

        private WorkRowData GetRow(AI.Settler settler) {
            float mood = _mood.GetMood(settler);
            return new WorkRowData {
                Name = Localization.Get(settler.Data.names.Name),
                Mood = Mathf.RoundToInt(mood).ToString(),
                MoodColor = mood < _moodConfig.Sad ? _config.Bad : mood > _moodConfig.Happy ? _config.Good : _config.Text,
                Priorities = _works.Select(w => Mathf.Clamp(_priorities.Get(settler, w), 0, MaxPriority)).ToArray()
            };
        }

        private void Change(int row, int column, int step) {
            AI.Settler settler = _shown[row];
            _priorities.Set(settler, _works[column], Step(_priorities.Get(settler, _works[column]), step));
            RefreshNow();
        }

        // У всех станет одинаково: на шаг дальше, чем у первого
        private void ChangeAll(int column, int step) {
            if (_shown.Count == 0) {
                return;
            }

            int priority = Step(_priorities.Get(_shown[0], _works[column]), step);
            _shown.ForEach(s => _priorities.Set(s, _works[column], priority));
            RefreshNow();
        }

        private void Select(int row) {
            AI.Settler settler = _shown[row];
            _toggle.isOn = false;
            _selection.SelectSettler(settler.GetComponent<SettlerSelectable>());
            _camera.CenterOn(settler.transform.position);
        }

        private static int Step(int priority, int step) => (priority + step + MaxPriority + 1) % (MaxPriority + 1);
    }
}
