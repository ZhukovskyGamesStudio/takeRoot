using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    // Настроение поселенцев. Считает хост: клиенту сгенерированный город пока не передаётся, поэтому и мысли по сети не идут
    public class MoodService : IMoodService, IUpdatable {
        private const float UpdateInterval = 1f;
        private const float MaxStep = 5f;
        private const string GriefKey = "погиб друг";
        private const float DeadCheckInterval = 2f;

        private readonly IUpdateService _updateService;
        private readonly INetworkService _network;
        private readonly SurvivalClock _clock;
        private readonly MoodConfig _config;
        private readonly MoodConditions _conditions;
        private readonly List<IThoughtSource> _sources = new();
        private readonly List<Action<AI.Settler, List<SpeedReason>>> _speedSources = new();
        private readonly List<SpeedReason> _speedReasons = new();
        private readonly Dictionary<AI.Settler, SettlerMind> _minds = new();
        private readonly List<string> _forgotten = new();
        private float _nextDeadCheck;

        public event Action<AI.Settler, AI.SettlerCondition> ConditionChanged;

        public MoodService(IUpdateService updateService, INetworkService network, SurvivalClock clock, MoodConfig config) {
            _updateService = updateService;
            _network = network;
            _clock = clock;
            _config = config;
            _conditions = new MoodConditions(config, this);
            _updateService.Register(this);
        }

        public float GetMood(AI.Settler settler) => GetMind(settler).Mood;
        public IReadOnlyList<Thought> GetThoughts(AI.Settler settler) => GetMind(settler).Thoughts;
        public void AddSource(IThoughtSource source) => _sources.Add(source);
        public void AddSpeedSource(Action<AI.Settler, List<SpeedReason>> collect) => _speedSources.Add(collect);

        public void Remember(AI.Settler settler, string key, float value, float hours) {
            Dictionary<string, Thought> memories = GetMind(settler).Memories;
            if (!memories.TryGetValue(key, out Thought memory)) {
                memories[key] = memory = new Thought { Key = key };
            }

            memory.Value = value;
            memory.HoursLeft = hours;
        }

        public float GetWorkSpeed(AI.Settler settler) {
            GetSpeedReasons(settler, _speedReasons);
            float speed = 1f;
            foreach (SpeedReason reason in _speedReasons) {
                speed *= reason.Factor;
            }

            return speed;
        }

        public void GetSpeedReasons(AI.Settler settler, List<SpeedReason> reasons) {
            reasons.Clear();
            reasons.Add(new SpeedReason(settler.Data.Condition == AI.SettlerCondition.Inspiration ? "вдохновение" : "настроение", GetMoodSpeed(settler)));
            foreach (Action<AI.Settler, List<SpeedReason>> collect in _speedSources) {
                collect(settler, reasons);
            }

            reasons.RemoveAll(r => Mathf.Approximately(r.Factor, 1f));
        }

        private float GetMoodSpeed(AI.Settler settler) {
            if (settler.Data.Condition == AI.SettlerCondition.Inspiration) {
                return _config.InspiredSpeed;
            }

            float mood = GetMood(settler);
            return mood < _config.Broken ? _config.BrokenSpeed : mood < _config.Sad ? _config.SadSpeed : mood > _config.Happy ? _config.HappySpeed : 1f;
        }

        // Каждого раз в секунду, но не всех в один кадр
        public void Update() {
            if (!_network.IsHost) {
                return;
            }

            IReadOnlyList<AI.Settler> settlers = ActiveObjects<AI.Settler>.All;
            for (int i = 0; i < settlers.Count; i++) {
                if (!settlers[i].IsReady) {
                    continue;
                }

                SettlerMind mind = GetMind(settlers[i]);
                if (Time.time >= mind.NextUpdate) {
                    UpdateMind(mind);
                }
            }

            if (Time.time >= _nextDeadCheck) {
                _nextDeadCheck = Time.time + DeadCheckInterval;
                MournDead();
            }
        }

        private void UpdateMind(SettlerMind mind) {
            float hours = Mathf.Min(Time.time - mind.LastUpdate, MaxStep) / _clock.SecondsInHour;
            mind.LastUpdate = Time.time;
            mind.NextUpdate = Time.time + UpdateInterval * Random.Range(0.9f, 1.1f);

            Age(mind.Memories, hours);
            Collect(mind);
            float target = Mathf.Clamp(_config.Base + mind.Thoughts.Sum(t => t.Value), 0f, 100f);
            // Новичок просыпается сразу с тем настроением, которого заслуживает место
            mind.Mood = mind.IsNew ? Mathf.Max(target, _config.Sad) : Mathf.MoveTowards(mind.Mood, target, _config.MoodPerHour * hours);
            mind.IsNew = false;

            _conditions.Update(mind, hours);
            ShowAsStress(mind);
            Hurry(mind);
        }

        // Ходьба: время шага по скорости, исходное остаётся из префаба
        private void Hurry(SettlerMind mind) {
            if (mind.Settler.Mover is Mover mover) {
                mind.StepTime ??= mover.moveTime;
                mover.SetMoveTime(mind.StepTime.Value / GetWorkSpeed(mind.Settler));
            }
        }

        private void Age(Dictionary<string, Thought> memories, float hours) {
            _forgotten.Clear();
            foreach (Thought memory in memories.Values) {
                memory.HoursLeft -= hours;
                if (memory.HoursLeft <= 0f) {
                    _forgotten.Add(memory.Key);
                }
            }

            foreach (string key in _forgotten) {
                memories.Remove(key);
            }
        }

        private void Collect(SettlerMind mind) {
            mind.Thoughts.Clear();
            foreach (IThoughtSource source in _sources) {
                source.Collect(mind.Settler, mind.Thoughts);
            }

            // Причина ещё на месте: воспоминание о ней второй раз не считается
            foreach (Thought memory in mind.Memories.Values) {
                if (mind.Thoughts.TrueForAll(t => t.Key != memory.Key)) {
                    mind.Thoughts.Add(memory);
                }
            }
        }

        // Старая шкала стресса — то же настроение наоборот: её читают аватарки и панели
        private static void ShowAsStress(SettlerMind mind) {
            AI.Settler_StressData stress = mind.Settler.Data.needs.Value.StressData;
            stress.currentStress = stress.maxStress * (1f - mind.Mood / 100f);
        }

        public void SetCondition(AI.Settler settler, AI.SettlerCondition condition) {
            if (settler.Data.Condition == condition) {
                return;
            }

            settler.Data.Condition = condition;
            ConditionChanged?.Invoke(settler, condition);
        }

        private SettlerMind GetMind(AI.Settler settler) {
            if (!_minds.TryGetValue(settler, out SettlerMind mind)) {
                _minds[settler] = mind = new SettlerMind(settler) { LastUpdate = Time.time, Mood = _config.Base };
            }

            return mind;
        }

        private void MournDead() {
            foreach (AI.Settler dead in _minds.Keys.Where(s => s == null || s.Data.Dead).ToList()) {
                _minds.Remove(dead);
                if (dead == null) {
                    continue;
                }

                foreach (AI.Settler friend in ActiveObjects<AI.Settler>.All) {
                    Remember(friend, GriefKey, friend.Race == dead.Race ? -_config.Grief : -_config.Grief / 2f, _config.GriefHours);
                }
            }
        }

        public void Dispose() {
            _updateService.Unregister(this);
        }
    }
}
