using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace Survival {
    public class MoodPresenter : TimedPresenter {
        private const float Interval = 0.5f;

        // Меньший вред сам пройдёт, писать о нём рано
        private const float VisibleHarm = 0.1f, SevereHarm = 0.6f;
        private static readonly Harm[] Harms = { Harm.Cold, Harm.Heat, Harm.Rust };

        private readonly MoodView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IMoodService _mood;
        private readonly IHealthService _health;
        private readonly IWoundService _wounds;
        private readonly ITraitService _traits;
        private readonly INetworkService _network;
        private AI.Settler _settler;
        private readonly List<SpeedReason> _speedReasons = new();

        public MoodPresenter(MoodView view, SurvivalUiConfig config, IMoodService mood, IHealthService health, IWoundService wounds, ITraitService traits, ISelectionService selection, INetworkService network, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _mood = mood;
            _health = health;
            _wounds = wounds;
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
            _view.SetMood(_mood.GetMood(_settler));
            _view.SetSpeed(GetSpeed());
        }

        // Счастливый, но сонный работает медленно: без причины это выглядит ошибкой
        private string GetSpeed() {
            _mood.GetSpeedReasons(_settler, _speedReasons);
            string speed = Localization.Get("Скорость работы {0} %", Mathf.RoundToInt(_mood.GetWorkSpeed(_settler) * 100f));
            return _speedReasons.Count == 0 ? speed : speed + ": " + string.Join(", ", _speedReasons.Select(r => $"{Localization.Get(r.Key)} {((r.Factor - 1f) * 100f).ToSigned()} %"));
        }

        private void ShowHarms() {
            List<WarningLineData> harms = Harms.Select(h => GetHarm(HarmText.GetNameKey(h), _health.GetExposure(_settler, h))).ToList();
            harms.Insert(0, GetHarm("ранен", _wounds.GetSeverity(_settler)));
            _view.SetHarms(harms.Where(h => h.Text != null).ToList());
        }

        private WarningLineData GetHarm(string nameKey, float value) {
            return value < VisibleHarm ? default : new WarningLineData {
                Text = Localization.Get(nameKey) + $" {Mathf.RoundToInt(value * 100f)} %", Color = value >= SevereHarm ? _config.Bad : _config.Text
            };
        }

        // Сначала то, что портит настроение, и худшее выше всех: за этим панель и открывают
        private void ShowThoughts() {
            List<Thought> thoughts = _mood.GetThoughts(_settler).Where(t => Mathf.RoundToInt(t.Value) != 0).OrderBy(t => t.Value > 0f).ThenByDescending(t => Mathf.Abs(t.Value)).ToList();
            _view.SetThoughts(thoughts.Select(t => new ThoughtLineData {
                Value = t.Value.ToSigned(), Text = Localization.Get(t.Key), Color = t.Value < 0f ? _config.Bad : _config.Good,
                Hint = t.HoursLeft is { } hours ? Localization.Get("ещё {0} ч", Mathf.Max(1, Mathf.RoundToInt(hours))) : null
            }).ToList());
        }
    }
}
