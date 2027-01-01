using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    // Настроение поселенцев. Считает хост. Второму игроку идёт настроение всех, а мысли только его поселенцев: чужих не показывают
    public class MoodService : IMoodService, IUpdatable {
        private const float UpdateInterval = 1f;
        private const float MaxStep = 5f;
        private const string GriefKey = "погиб друг";
        private const float DeadCheckInterval = 2f;
        private const float FactorStep = 0.01f;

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

        public MoodService(IUpdateService updateService, INetworkService network, SurvivalClock clock, MoodConfig config, ISharingService sharing) {
            _updateService = updateService;
            _network = network;
            _clock = clock;
            _config = config;
            _conditions = new MoodConditions(config, this);
            _updateService.Register(this);
            sharing.ShareEach("mood", () => ActiveObjects<AI.Settler>.All, (writer, settler) => writer.WriteReference(settler), WriteMood, SettlerSharing.FindReady, ReadMood);
            sharing.ShareEach("thoughts", GetPartnerSettlers, (writer, settler) => writer.WriteReference(settler), WriteThoughts, SettlerSharing.FindReady, ReadThoughts, 1f);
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
            if (!_network.IsHost) {
                reasons.AddRange(GetMind(settler).SpeedReasons);
                return;
            }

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

        private IEnumerable<AI.Settler> GetPartnerSettlers() {
            Race race = _network.MyRace.Value.GetOther();
            return ActiveObjects<AI.Settler>.All.Where(s => s.Race == race);
        }

        private void WriteMood(SharedWriter writer, AI.Settler settler) {
            writer.WriteRounded(GetMood(settler), 1f);
            writer.Write((byte)settler.Data.Condition);
        }

        private void ReadMood(SharedReader reader, AI.Settler settler) {
            SettlerMind mind = GetMind(settler);
            mind.Mood = reader.ReadRounded(1f);
            ShowAsStress(mind);
            SetCondition(settler, (AI.SettlerCondition)reader.ReadByte());
        }

        private void WriteThoughts(SharedWriter writer, AI.Settler settler) {
            List<Thought> thoughts = GetMind(settler).Thoughts;
            writer.Write((byte)thoughts.Count);
            foreach (Thought thought in thoughts) {
                writer.Write(thought.Key);
                writer.Write(thought.Hint ?? string.Empty);
                writer.Write((sbyte)Mathf.RoundToInt(thought.Value));
                // Ноль — причина ещё на месте
                writer.Write((byte)(thought.HoursLeft is { } hours ? Mathf.Clamp(Mathf.RoundToInt(hours), 1, byte.MaxValue) : 0));
            }

            GetSpeedReasons(settler, _speedReasons);
            writer.Write((byte)_speedReasons.Count);
            foreach (SpeedReason reason in _speedReasons) {
                writer.Write(reason.Key);
                writer.WriteRounded(reason.Factor, FactorStep);
            }
        }

        private void ReadThoughts(SharedReader reader, AI.Settler settler) {
            SettlerMind mind = GetMind(settler);
            mind.Thoughts.Clear();
            for (int i = reader.ReadByte(); i > 0; i--) {
                string key = reader.ReadString(), hint = reader.ReadString();
                float value = reader.ReadSByte();
                byte hours = reader.ReadByte();
                mind.Thoughts.Add(new Thought(key, value, hint.Length > 0 ? hint : null) { HoursLeft = hours > 0 ? hours : null });
            }

            mind.SpeedReasons.Clear();
            for (int i = reader.ReadByte(); i > 0; i--) {
                mind.SpeedReasons.Add(new SpeedReason(reader.ReadString(), reader.ReadRounded(FactorStep)));
            }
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
