using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Раз в день-полтора ставит игроков перед выбором, если для него есть повод. Каждый случается за партию один раз.
    // Считает только хост, по сети ни окна, ни последствия не передаются: город открыт лишь в соло
    public class ChoiceService : IChoiceService, IUpdatable {
        private const float Interval = 2f;

        private readonly ChoicesConfig _config;
        private readonly List<IChoice> _choices;
        private readonly ColonyEffects _effects;
        private readonly IDialogService _dialogs;
        private readonly IWeatherService _weather;
        private readonly INetworkService _network;
        private readonly IUpdateService _update;
        private readonly GameClock _time;
        private float _nextCheck, _nextOffer;

        public ChoiceService(ChoicesConfig config, List<IChoice> choices, ColonyEffects effects, IDialogService dialogs, IWeatherService weather, INetworkService network, IUpdateService update, GameClock time) {
            _config = config;
            _choices = choices;
            _effects = effects;
            _dialogs = dialogs;
            _weather = weather;
            _network = network;
            _update = update;
            _time = time;
            dialogs.Closed += Postpone;
            update.Register(this);
        }

        public void Update() {
            if (Time.time < _nextCheck || !_network.IsHost) {
                return;
            }

            _nextCheck = Time.time + Interval;
            _effects.Refresh();
            bool isSeason = _weather.Season.Value is Season.Winter or Season.Spring;
            if (isSeason && _time.Hours >= _nextOffer && _weather.Hour >= _config.DayHours.x && _weather.Hour < _config.DayHours.y && _dialogs.Current == null) {
                Offer();
            }
        }

        public bool Offer() {
            int index = _choices.FindIndex(c => c.CanOffer());
            if (index < 0) {
                return false;
            }

            _dialogs.Show(_choices[index].Create());
            _choices.RemoveAt(index);
            _nextOffer = _time.Hours + Random.Range(_config.HoursBetween.x, _config.HoursBetween.y);
            return true;
        }

        private void Postpone() {
            _nextOffer = Mathf.Max(_nextOffer, _time.Hours + _config.HoursAfterDialog);
        }

        public void Dispose() {
            _dialogs.Closed -= Postpone;
            _effects.Dispose();
            _update.Unregister(this);
        }
    }
}
