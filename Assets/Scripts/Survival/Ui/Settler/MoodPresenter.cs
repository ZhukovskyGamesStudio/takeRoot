using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace Survival {
    public class MoodPresenter : TimedPresenter {
        private const float Interval = 0.5f;
        private const int MaxNeeds = 3;

        // Меньший вред сам пройдёт, писать о нём рано
        private const float VisibleHarm = 0.1f, SevereHarm = 0.6f;
        private static readonly Harm[] Harms = { Harm.Cold, Harm.Heat, Harm.Rust };

        private readonly MoodView _view;
        private readonly SurvivalUiConfig _config;
        private readonly MoodConfig _moodConfig;
        private readonly IMoodService _mood;
        private readonly IHealthService _health;
        private readonly ITraitService _traits;
        private readonly INetworkService _network;
        private AI.Settler _settler;

        public MoodPresenter(MoodView view, SurvivalUiConfig config, MoodConfig moodConfig, IMoodService mood, IHealthService health, ITraitService traits, ISelectionService selection, INetworkService network, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _moodConfig = moodConfig;
            _mood = mood;
            _health = health;
            _traits = traits;
            _network = network;
            _view.Init();
            selection.SelectedReactive.Subscribe(OnSelected).AddTo(Subscriptions);
        }

        // Мысли чужих поселенцев не видны, как и остальная их панель
        private void OnSelected(Selectable selectable) {
            _settler = selectable is SettlerSelectable settler && settler.Settler.Race == _network.MyRace.Value ? settler.Settler : null;
            _view.gameObject.SetActive(_settler != null);
            RefreshNow();
        }

        protected override void Refresh() {
            if (_settler == null) {
                return;
            }

            if (_settler.Data.Dead) {
                OnSelected(null);
                return;
            }

            ShowMood();
            ShowHarms();
            ShowThoughts();
            _view.SetTraits(_traits.Get(_settler).Select(t => new TraitLineData {
                Icon = _config.GetIcon(t), Name = Localization.Get(_traits.GetName(t)), Description = Localization.Get(_traits.GetDescription(t))
            }).ToList());
        }

        private void ShowMood() {
            float mood = _mood.GetMood(_settler);
            (string key, Color color) = mood < _moodConfig.Broken ? ("на грани срыва", _config.Bad)
                : mood < _moodConfig.Sad ? ("грустит", _config.Bad)
                : mood <= _moodConfig.Happy ? ("в порядке", _config.Text)
                : ("в восторге", _config.Good);
            _view.SetMood(mood, Localization.Get("{0}, скорость работы {1} %", key, Mathf.RoundToInt(_mood.GetWorkSpeed(_settler) * 100f)), color);
        }

        private void ShowHarms() {
            _view.SetHarms(Harms.Select(h => (Harm: h, Value: _health.GetExposure(_settler, h))).Where(h => h.Value >= VisibleHarm).Select(h => new WarningLineData {
                Text = Localization.Get(HarmText.GetNameKey(h.Harm)) + $" {Mathf.RoundToInt(h.Value * 100f)} %",
                Color = h.Value >= SevereHarm ? _config.Bad : _config.Text,
                Hint = Localization.Get(HarmText.GetAdviceKey(h.Harm))
            }).ToList());
        }

        // Сначала то, что портит настроение, и худшее выше всех: за этим панель и открывают
        private void ShowThoughts() {
            List<Thought> thoughts = _mood.GetThoughts(_settler).Where(t => Mathf.RoundToInt(t.Value) != 0).OrderBy(t => t.Value > 0f).ThenByDescending(t => Mathf.Abs(t.Value)).ToList();
            _view.SetNeeds(thoughts.Where(t => t.Value < 0f && !string.IsNullOrEmpty(t.Hint)).Select(t => Localization.Get(t.Hint)).Distinct().Take(MaxNeeds).ToList());
            _view.SetThoughts(thoughts.Select(t => new ThoughtLineData {
                Value = t.Value.ToSigned(), Text = Localization.Get(t.Key), Color = t.Value < 0f ? _config.Bad : _config.Good, Hint = GetHint(t)
            }).ToList());
        }

        private static string GetHint(Thought thought) {
            string left = thought.HoursLeft is { } hours ? Localization.Get("Пройдёт через {0} ч", Mathf.Max(1, Mathf.RoundToInt(hours))) : null;
            string[] parts = { string.IsNullOrEmpty(thought.Hint) ? null : Localization.Get(thought.Hint), left };
            return string.Join("\n", parts.Where(p => p != null));
        }
    }
}
