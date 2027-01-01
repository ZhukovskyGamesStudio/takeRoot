using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    // Вред от места копится часами и в удобном месте проходит, поэтому игрок успевает заметить и увести поселенца. Считает только хост, второй игрок получает шкалы
    public class HealthService : IHealthService, IUpdatable {
        private const float UpdateInterval = 1f;
        private const float MaxStep = 5f;
        private const float ExposureStep = 0.01f;

        private readonly IUpdateService _updateService;
        private readonly INetworkService _network;
        private readonly GameClock _clock;
        private readonly MoodConfig _config;
        private readonly SettlerComfort _comfort;
        private readonly IClimateService _climate;
        private readonly IFilthService _filth;
        private readonly IRoomService _rooms;
        private readonly Dictionary<AI.Settler, SettlerHealth> _healths = new();
        private readonly List<(AI.Settler settler, float hp, AI.DeathCause cause)> _dying = new();

        public event Action<AI.Settler, Harm, bool> Worsened;

        public HealthService(IUpdateService updateService, INetworkService network, GameClock clock, MoodConfig config, SettlerComfort comfort, IClimateService climate, IFilthService filth, IRoomService rooms, ISharingService sharing) {
            _updateService = updateService;
            _network = network;
            _clock = clock;
            _config = config;
            _comfort = comfort;
            _climate = climate;
            _filth = filth;
            _rooms = rooms;
            _updateService.Register(this);
            sharing.ShareEach("health", () => ActiveObjects<AI.Settler>.All, (writer, settler) => writer.WriteReference(settler), Write, SettlerSharing.FindReady, Read, 1f);
        }

        public float GetExposure(AI.Settler settler, Harm harm) => GetHealth(settler).Exposure[(int)harm];

        public void AddExposure(AI.Settler settler, Harm harm, float amount) {
            SettlerHealth health = GetHealth(settler);
            health.Exposure[(int)harm] = Mathf.Clamp01(health.Exposure[(int)harm] + amount);
        }

        // Самое плохое решает: замёрзший и заржавевший не медленнее вдвойне
        public float GetSpeed(AI.Settler settler) {
            float worst = Mathf.Max(GetHealth(settler).Exposure);
            return worst >= _config.Severe ? _config.SevereSpeed : worst >= _config.Warning ? _config.WarningSpeed : 1f;
        }

        public void Update() {
            if (!_network.IsHost) {
                return;
            }

            IReadOnlyList<AI.Settler> settlers = ActiveObjects<AI.Settler>.All;
            for (int i = 0; i < settlers.Count; i++) {
                if (!settlers[i].IsReady) {
                    continue;
                }

                SettlerHealth health = GetHealth(settlers[i]);
                if (Time.time >= health.NextUpdate) {
                    float hours = _clock.ToHours(Mathf.Min(Time.time - health.LastUpdate, MaxStep));
                    health.LastUpdate = Time.time;
                    health.NextUpdate = Time.time + UpdateInterval * Random.Range(0.9f, 1.1f);
                    UpdateHealth(settlers[i], health, hours);
                }
            }

            // Погибший уходит из списка поселенцев, поэтому не посреди обхода
            foreach ((AI.Settler settler, float hp, AI.DeathCause cause) in _dying) {
                Damage(settler, hp, cause);
            }

            _dying.Clear();
        }

        private void UpdateHealth(AI.Settler settler, SettlerHealth health, float hours) {
            if (AI.Settler.GlobalGodmode || settler.Data.Dead) {
                return;
            }

            float temperature = _climate.GetTemperature(settler.PosOnGrid);
            (float coldLimit, float heatLimit) = _comfort.GetDanger(settler);
            Change(settler, health, Harm.Cold, GetGrowth(coldLimit - temperature, _config.ColdBase, _config.ColdPerDegree), _config.RecoveryPerHour, hours);
            Change(settler, health, Harm.Heat, GetGrowth(temperature - heatLimit, _config.HeatBase, _config.HeatPerDegree), _config.RecoveryPerHour, hours);
            Change(settler, health, Harm.Rust, GetRust(settler, temperature), GetRustRecovery(settler), hours);

            float loss = GetNeedsLoss(settler, out AI.DeathCause cause);
            foreach (Harm harm in SettlerHealth.Harms) {
                float exposure = health.Exposure[(int)harm];
                if (exposure >= _config.Severe) {
                    float harmLoss = _config.HpLossPerHour * Mathf.InverseLerp(_config.Severe, 1f, exposure);
                    cause = harmLoss > loss ? GetCause(harm) : cause;
                    loss += harmLoss;
                }
            }

            if (loss > 0f) {
                _dying.Add((settler, loss * hours, cause));
            } else {
                Settler_Needs needs = settler.Data.needs.Value;
                needs.Hp = Mathf.Min(needs.MaxHp, needs.Hp + _config.HpRecoveryPerHour * hours * Mathf.Lerp(_config.DirtyHpRecovery, 1f, _filth.GetCleanliness(_rooms.Get(settler.PosOnGrid))));
            }
        }

        private float GetRustRecovery(AI.Settler settler) {
            if (_comfort.IsTooDamp(settler)) {
                return 0f;
            }

            return _comfort.GetHumidityExcess(settler) <= 0f ? _config.RustRecoveryPerHour : _config.RustRecoveryPerHour * _config.HumidRecovery;
        }

        // На морозе вода замёрзла, и сырой воздух железу не страшен
        private float GetRust(AI.Settler settler, float temperature) {
            if (settler.Race != Race.Robots) {
                return 0f;
            }

            return _comfort.IsInRain(settler) ? _config.RustInRain : temperature > 0f && _comfort.IsTooDamp(settler) ? _config.RustInDamp : 0f;
        }

        // Пустой кулер и забытый уход убивают не мгновенно: сначала уходит здоровье
        private float GetNeedsLoss(AI.Settler settler, out AI.DeathCause cause) {
            Settler_Needs needs = settler.Data.needs.Value;
            bool isStarving = needs.SatietyData.currentSatiety <= 0f, isNeglected = needs.CareData.currentCare <= 0f && needs.Hp > needs.MaxHp * _config.NeglectHpFloor;
            cause = isStarving || !isNeglected ? AI.DeathCause.Hunger : AI.DeathCause.Care;
            return (isStarving ? _config.ThirstHpLossPerHour : 0f) + (isNeglected ? _config.NeglectHpLossPerHour : 0f);
        }

        private static float GetGrowth(float excess, float basis, float perDegree) => excess > 0f ? basis + excess * perDegree : 0f;

        private void Change(AI.Settler settler, SettlerHealth health, Harm harm, float growth, float recovery, float hours) {
            int index = (int)harm;
            health.Exposure[index] = Mathf.Clamp01(health.Exposure[index] + (growth > 0f ? growth : -recovery) * hours);
            int stage = health.Exposure[index] >= _config.Severe ? 2 : health.Exposure[index] >= _config.Warning ? 1 : 0;
            if (stage > health.Stage[index]) {
                Worsened?.Invoke(settler, harm, stage == 2);
            }

            // Запас, чтобы у самого порога не предупреждать снова и снова
            if (stage > health.Stage[index] || health.Exposure[index] < _config.Warning / 2f) {
                health.Stage[index] = stage;
            }
        }

        public void Damage(AI.Settler settler, float hp, AI.DeathCause cause) {
            if (settler == null || settler.Data.Dead || AI.Settler.GlobalGodmode) {
                return;
            }

            Settler_Needs needs = settler.Data.needs.Value;
            needs.Hp = Mathf.Max(0f, needs.Hp - hp);
            if (needs.Hp <= 0f && !AI.Settler.Immortal) {
                settler.Die(cause);
            }
        }

        private void Write(SharedWriter writer, AI.Settler settler) {
            SettlerHealth health = GetHealth(settler);
            for (int i = 0; i < SettlerHealth.Harms.Length; i++) {
                writer.WriteRounded(health.Exposure[i], ExposureStep);
                writer.Write((byte)health.Stage[i]);
            }
        }

        private void Read(SharedReader reader, AI.Settler settler) {
            SettlerHealth health = GetHealth(settler);
            for (int i = 0; i < SettlerHealth.Harms.Length; i++) {
                health.Exposure[i] = reader.ReadRounded(ExposureStep);
                int stage = reader.ReadByte(), old = health.Stage[i];
                health.Stage[i] = stage;
                if (stage > old) {
                    Worsened?.Invoke(settler, SettlerHealth.Harms[i], stage == 2);
                }
            }
        }

        private static AI.DeathCause GetCause(Harm harm) {
            return harm switch {
                Harm.Cold => AI.DeathCause.Cold,
                Harm.Heat => AI.DeathCause.Overheat,
                _ => AI.DeathCause.Rust
            };
        }

        private SettlerHealth GetHealth(AI.Settler settler) {
            if (!_healths.TryGetValue(settler, out SettlerHealth health)) {
                _healths[settler] = health = new SettlerHealth { LastUpdate = Time.time };
            }

            return health;
        }

        public void Dispose() {
            _updateService.Unregister(this);
        }
    }
}
