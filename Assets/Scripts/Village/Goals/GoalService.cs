using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Ведёт обоих игроков по партии. Считает только хост, второй игрок получает готовый список
    public class GoalService : IGoalService, IUpdatable {
        private const string GoalsKey = "goals", ProgressKey = "goals progress";
        private const float Interval = 1f, DoneTime = 10f;

        private readonly GoalBook _book;
        private readonly List<List<GoalPlan>> _chains = new();
        private readonly List<Goal> _current = new();

        // Последний счёт от хоста
        private readonly List<(int progress, int target)> _progress = new();
        private readonly INetworkService _network;
        private readonly IUpdateService _update;
        private float _nextTime;

        public IReadOnlyList<Goal> Current => _current;
        public event Action Changed;

        // book == null на нарисованной карте: там целей нет
        public GoalService(GoalBook book, INetworkService network, IUpdateService update, ISharingService sharing) {
            _book = book;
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
            bool hasChanged = false;
            foreach (List<GoalPlan> chain in _chains) {
                hasChanged |= Advance(chain);
            }

            if (hasChanged | Collect()) {
                Changed?.Invoke();
            }
        }

        private void WriteGoals(SharedWriter writer) {
            writer.Write((byte)_current.Count);
            foreach (Goal goal in _current) {
                writer.Write((byte)goal.Race);
                Phrase.Write(writer, goal.Title);
            }
        }

        private void ReadGoals(SharedReader reader) {
            _current.Clear();
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++) {
                _current.Add(new Goal { Race = (Race)reader.ReadByte(), Title = Phrase.Read(reader) });
            }

            ApplyProgress();
            Changed?.Invoke();
        }

        private void WriteProgress(SharedWriter writer) {
            writer.Write((byte)_current.Count);
            foreach (Goal goal in _current) {
                writer.Write(goal.Progress);
                writer.Write(goal.Target);
            }
        }

        private void ReadProgress(SharedReader reader) {
            _progress.Clear();
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++) {
                _progress.Add((reader.ReadInt32(), reader.ReadInt32()));
            }

            ApplyProgress();
            Changed?.Invoke();
        }

        // Счёт идёт подряд по всем показанным целям. Счёт от другого списка не подходит, свой придёт следом
        private void ApplyProgress() {
            if (_current.Count != _progress.Count) {
                return;
            }

            for (int i = 0; i < _current.Count; i++) {
                (_current[i].Progress, _current[i].Target) = _progress[i];
            }
        }

        public void Dispose() {
            _update.Unregister(this);
        }

        // Сделанное наперёд закрывается сразу, поэтому цепочка может проскочить несколько целей. Показанная ещё постоит с отметкой
        private bool Advance(List<GoalPlan> chain) {
            bool hasChanged = false;
            while (chain.Count > 0 && chain[0].IsOpen) {
                GoalPlan plan = chain[0];
                if (!plan.IsDone) {
                    hasChanged |= plan.Measure();
                    if (!plan.IsDone) {
                        break;
                    }

                    plan.HideTime = _current.Contains(plan.Goal) ? Time.time + DoneTime : 0f;
                }

                if (Time.time < plan.HideTime) {
                    break;
                }

                chain.RemoveAt(0);
            }

            return hasChanged;
        }

        private bool Collect() {
            List<Goal> shown = new();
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
    }
}
