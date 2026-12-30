using System;
using System.Collections.Generic;
using UniRx;

namespace Survival {
    public class ChronicleService : IChronicleService, IDisposable {
        private readonly List<ChronicleLine> _lines = new();
        private readonly GameHours _time;
        private readonly IPopulationService _population;
        private readonly IGoalService _goals;
        private readonly IDisposable _season;

        public IReadOnlyList<ChronicleLine> Lines => _lines;

        public ChronicleService(GameHours time, IPopulationService population, IGoalService goals, IWeatherService weather) {
            _time = time;
            _population = population;
            _goals = goals;
            _population.Arrived += OnArrived;
            _population.Died += OnDied;
            _goals.Completed += OnCompleted;
            _season = weather.Season.Skip(1).Subscribe(OnSeason);
        }

        public void Record(string key, params object[] args) {
            _lines.Add(new ChronicleLine { Day = _time.Day, Text = Localization.Get(key, args) });
        }

        public void Dispose() {
            _population.Arrived -= OnArrived;
            _population.Died -= OnDied;
            _goals.Completed -= OnCompleted;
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
