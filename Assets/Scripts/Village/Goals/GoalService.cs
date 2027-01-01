using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Ведёт обоих игроков по партии и замечает её конец. Считает только хост: по сети цели не передаются, город открыт лишь в соло
    public class GoalService : IGoalService, IUpdatable {
        private const float Interval = 1f;

        private readonly GoalBook _book;
        private readonly StateGoals _state;
        private readonly List<List<GoalPlan>> _chains = new();
        private readonly List<Goal> _current = new();
        private readonly IPopulationService _population;
        private readonly INetworkService _network;
        private readonly IUpdateService _update;
        private float _nextTime;
        private bool _hasWon, _hasLost;

        public IReadOnlyList<Goal> Current => _current;
        public event Action Changed;
        public event Action<Goal> Completed;
        public event Action<bool> Finished;

        // book == null на нарисованной карте: там целей нет
        public GoalService(GoalBook book, StateGoals state, IPopulationService population, INetworkService network, IUpdateService update) {
            _book = book;
            _state = state;
            _population = population;
            _network = network;
            _update = update;
            if (book != null) {
                _chains = book.CreateChains();
                update.Register(this);
            }
        }

        public void Update() {
            if (Time.time < _nextTime || !_network.IsHost) {
                return;
            }

            _nextTime = Time.time + Interval;
            _book.Watch();
            _state.Refresh();
            bool hasChanged = false;
            foreach (List<GoalPlan> chain in _chains) {
                hasChanged |= Advance(chain);
            }

            if (hasChanged | Collect()) {
                Changed?.Invoke();
            }

            CheckEnd();
        }

        public void Dispose() {
            _update.Unregister(this);
        }

        // Сделанное наперёд закрывается сразу, поэтому цепочка может проскочить несколько целей.
        // Цель, чьё время прошло, пропускаем: к зиме готовиться поздно, когда она уже идёт
        private bool Advance(List<GoalPlan> chain) {
            bool hasChanged = false;
            while (chain.Count > 0) {
                GoalPlan plan = chain[0];
                if (!plan.IsOpen) {
                    if (chain.Count == 1 || !chain[1].IsOpen) {
                        break;
                    }

                    chain.RemoveAt(0);
                    continue;
                }

                hasChanged |= plan.Measure();
                if (!plan.IsDone) {
                    break;
                }

                chain.RemoveAt(0);
                Completed?.Invoke(plan.Goal);
            }

            return hasChanged;
        }

        private bool Collect() {
            List<Goal> shown = new();
            _state.AddOpen(shown);
            foreach (List<GoalPlan> chain in _chains) {
                if (chain.Count > 0 && chain[0].IsOpen) {
                    shown.Add(chain[0].Goal);
                }
            }

            bool hasChanged = shown.Count != _current.Count || shown.Exists(g => !_current.Contains(g));
            _current.Clear();
            _current.AddRange(shown);
            return hasChanged;
        }

        // Победа и поражение случаются по разу, после них можно играть дальше
        private void CheckEnd() {
            if (!_hasWon && _book.HasSurvivedWinter && _book.IsDenCleared) {
                _hasWon = true;
                Finished?.Invoke(true);
            } else if (!_hasLost && _population.DeathsCount > 0 && _population.Count(Race.Plants) + _population.Count(Race.Robots) == 0) {
                _hasLost = true;
                Finished?.Invoke(false);
            }
        }
    }
}
