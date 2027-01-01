using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Ведёт обоих игроков по партии и замечает её конец. Считает только хост, второй игрок получает готовый список
    public class GoalService : IGoalService, IUpdatable {
        private const string GoalsKey = "goals", ProgressKey = "goals progress";
        private const float Interval = 1f;

        private readonly GoalBook _book;
        private readonly StateGoals _state;
        private readonly List<List<GoalPlan>> _chains = new();
        private readonly List<Goal> _current = new();

        // Последний счёт от хоста
        private readonly List<(int progress, int target)> _progress = new();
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
        public GoalService(GoalBook book, StateGoals state, IPopulationService population, INetworkService network, IUpdateService update, ISharingService sharing) {
            _book = book;
            _state = state;
            _population = population;
            _network = network;
            _update = update;
            // Счёт меняется часто, а тексты длинные и почти всегда прежние
            sharing.Share(GoalsKey, WriteGoals, ReadGoals);
            sharing.Share(ProgressKey, WriteProgress, ReadProgress);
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

        private void WriteGoals(SharedWriter writer) {
            writer.Write((byte)_current.Count);
            foreach (Goal goal in _current) {
                writer.Write((byte)goal.Race);
                writer.Write(goal.IsFromState);
                Phrase.Write(writer, goal.Title);
                Phrase.Write(writer, goal.Hint);
                writer.Write(goal.Place.HasValue);
                writer.Write(goal.Place ?? Vector2.zero);
                writer.Write((byte)goal.Steps.Count);
                foreach (GoalStep step in goal.Steps) {
                    Phrase.Write(writer, step.Title);
                }
            }
        }

        private void ReadGoals(SharedReader reader) {
            _current.Clear();
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++) {
                Goal goal = new() { Race = (Race)reader.ReadByte(), IsFromState = reader.ReadBoolean(), Title = Phrase.Read(reader), Hint = Phrase.Read(reader) };
                bool hasPlace = reader.ReadBoolean();
                Vector2 place = reader.ReadPosition();
                goal.Place = hasPlace ? place : null;
                int steps = reader.ReadByte();
                for (int j = 0; j < steps; j++) {
                    goal.Steps.Add(new GoalStep { Title = Phrase.Read(reader), Target = 1 });
                }

                _current.Add(goal);
            }

            ApplyProgress();
            Changed?.Invoke();
        }

        private void WriteProgress(SharedWriter writer) {
            int count = 0;
            foreach (Goal goal in _current) {
                count += goal.Steps.Count;
            }

            writer.Write((ushort)count);
            foreach (Goal goal in _current) {
                foreach (GoalStep step in goal.Steps) {
                    writer.Write(step.Progress);
                    writer.Write(step.Target);
                }
            }
        }

        private void ReadProgress(SharedReader reader) {
            _progress.Clear();
            int count = reader.ReadUInt16();
            for (int i = 0; i < count; i++) {
                _progress.Add((reader.ReadInt32(), reader.ReadInt32()));
            }

            ApplyProgress();
            Changed?.Invoke();
        }

        // Счёт идёт подряд по всем шагам показанных целей. Счёт от другого списка не подходит, свой придёт следом
        private void ApplyProgress() {
            List<GoalStep> steps = new();
            foreach (Goal goal in _current) {
                steps.AddRange(goal.Steps);
            }

            if (steps.Count != _progress.Count) {
                return;
            }

            for (int i = 0; i < steps.Count; i++) {
                (steps[i].Progress, steps[i].Target) = _progress[i];
            }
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
