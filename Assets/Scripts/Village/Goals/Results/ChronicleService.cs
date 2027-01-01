using System;
using System.Collections.Generic;
using UniRx;

namespace Survival {
    public class ChronicleService : IChronicleService, IDisposable {
        private const string SharedKey = "chronicle";

        private readonly List<ChronicleLine> _lines = new();
        private readonly INetworkService _network;
        private readonly GameClock _time;
        private readonly IPopulationService _population;
        private readonly IGoalService _goals;
        private readonly ICrowdService _crowd;
        private readonly IDenService _den;
        private readonly IDisposable _season;

        public IReadOnlyList<ChronicleLine> Lines => _lines;

        public ChronicleService(GameClock time, IPopulationService population, IGoalService goals, IWeatherService weather, ICrowdService crowd, IDenService den, INetworkService network, ISharingService sharing) {
            _network = network;
            sharing.Share(SharedKey, Write, Read);
            _time = time;
            _population = population;
            _goals = goals;
            _crowd = crowd;
            _den = den;
            _population.Arrived += OnArrived;
            _population.Died += OnDied;
            _goals.Completed += OnCompleted;
            _crowd.Passed += OnCrowdPassed;
            _den.Cleared += OnDenCleared;
            _season = weather.Season.Skip(1).Subscribe(OnSeason);
        }

        public void Record(string key, params object[] args) {
            if (_network.IsHost) {
                _lines.Add(new ChronicleLine { Day = _time.Day, Text = Phrase.Of(key, args) });
            }
        }

        private void Write(SharedWriter writer) {
            writer.Write((ushort)_lines.Count);
            foreach (ChronicleLine line in _lines) {
                writer.Write((ushort)line.Day);
                Phrase.Write(writer, line.Text);
            }
        }

        private void Read(SharedReader reader) {
            _lines.Clear();
            int count = reader.ReadUInt16();
            for (int i = 0; i < count; i++) {
                _lines.Add(new ChronicleLine { Day = reader.ReadUInt16(), Text = Phrase.Read(reader) });
            }
        }

        public void Dispose() {
            _population.Arrived -= OnArrived;
            _population.Died -= OnDied;
            _goals.Completed -= OnCompleted;
            _crowd.Passed -= OnCrowdPassed;
            _den.Cleared -= OnDenCleared;
            _season.Dispose();
        }

        // Стартовая группа в летопись не попадает: она уже здесь
        private void OnArrived(AI.Settler settler) {
            if (_time.Day > 1) {
                Record("в поселении новенький: {0}", settler.Data.names.Name);
            }
        }

        private void OnDied(AI.Settler settler) => Record("не стало поселенца: {0}", settler.Data.names.Name);
        private void OnCompleted(Goal goal) => Record("сделано: {0}", goal.Title);

        private void OnCrowdPassed(bool isHarmless) => Record(isHarmless ? "переждали толпу людей, все целы" : "толпа людей застала нас врасплох");
        private void OnDenCleared() => Record("медведь ушёл из магазина");

        private void OnSeason(Season season) {
            Record(season switch {
                Season.Autumn => "наступила осень",
                Season.Winter => "наступила зима",
                Season.Spring => "наступила весна",
                _ => "наступило лето"
            });
        }
    }
}
