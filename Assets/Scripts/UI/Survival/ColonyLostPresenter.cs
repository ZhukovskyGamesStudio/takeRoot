using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    // Конец партии: в поселении никого не осталось. Каждый игрок закрывает своё окно сам
    public class ColonyLostPresenter : IDisposable {
        private readonly IPopulationService _population;
        private readonly GameClock _time;
        private readonly DialogWindow _prefab;
        private readonly Transform _root;
        private readonly Action _exit;
        private DialogWindow _window;

        public ColonyLostPresenter(IPopulationService population, GameClock time, DialogWindow prefab, Transform root, Action exit) {
            _population = population;
            _time = time;
            _prefab = prefab;
            _root = root;
            _exit = exit;
            _population.Died += OnDied;
        }

        public void Dispose() {
            _population.Died -= OnDied;
        }

        private void OnDied(AI.Settler settler) {
            if (_window != null || _population.Count(Race.Plants) + _population.Count(Race.Robots) > 0) {
                return;
            }

            _window = Object.Instantiate(_prefab, _root);
            _window.Show("Никого не осталось", Phrase.Join("\n", new Phrase[] { Phrase.Of("Прожито дней: {0}", _time.Day), Phrase.Of("Погибло: {0}", _population.DeathsCount) }),
                ("Осмотреться", () => Object.Destroy(_window.gameObject)), ("В меню", _exit));
        }
    }
}
