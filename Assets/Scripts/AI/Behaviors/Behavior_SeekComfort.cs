using System;
using AI.Node;
using Survival;
using UnityEngine;

namespace AI.Behaviors {
    // Замёрзший бросает дела и идёт греться, перегретый — остывать, робот — прятаться от дождя.
    // Уходит, когда вред уже заметен, а возвращается, только когда почти прошёл: иначе бегал бы туда-сюда
    public class Behavior_SeekComfort : BTNode {
        private const float CheckInterval = 1f, RetryDelay = 15f;
        private const float Recovered = 0.06f;

        private readonly Settler _settler;
        private readonly IComfortService _comfort;
        private readonly IHealthService _health;
        private readonly MoodConfig _config;

        // Кто сутками грелся в чужом доме вдали от кулера, умирал от жажды: на пороге смерти холод терпят
        private readonly Func<bool> _isParched;
        private float _nextCheckTime;
        private Vector2Int _place;

        public bool IsActive { get; private set; }

        private Settler_Needs Needs => _settler.Data.needs.Value;

        public Behavior_SeekComfort(Settler settler, IComfortService comfort, IHealthService health, MoodConfig config, Func<bool> isParched) {
            _settler = settler;
            _comfort = comfort;
            _health = health;
            _config = config;
            _isParched = isParched;
        }

        // Зовётся до нужд: спящего на морозе надо разбудить, а пьющего лучше не трогать
        public bool ShouldStart() {
            if (IsActive || Time.time < _nextCheckTime) {
                return false;
            }

            _nextCheckTime = Time.time + CheckInterval;
            float harm = GetHarm();
            if (harm < _config.Warning || harm < _config.Severe && (Needs.SatietyData.isDrinking || Needs.SatietyData.LowSatiety) || !_comfort.IsHarmful(_settler, _settler.PosOnGrid) || _isParched()) {
                return false;
            }

            if (TryPickPlace()) {
                return true;
            }

            _nextCheckTime = Time.time + RetryDelay;
            return false;
        }

        public void Begin() {
            IsActive = true;
        }

        public override BTNodeState Evaluate() {
            Vector3 position = new(_place.x, _place.y);
            if (!_settler.Mover.IsAtPosition(position)) {
                if (!_settler.Mover.HasPath(position)) {
                    return Finish(BTNodeState.Failure);
                }

                _settler.Mover.MoveTo(position);
                return _state = BTNodeState.Running;
            }

            if (Time.time < _nextCheckTime) {
                return _state = BTNodeState.Running;
            }

            _nextCheckTime = Time.time + CheckInterval;
            // И здесь стало плохо: печка погасла, дверь выломали
            if (_comfort.IsHarmful(_settler, _place) && !TryPickPlace()) {
                _nextCheckTime = Time.time + RetryDelay;
                return Finish(BTNodeState.Failure);
            }

            // Недогретый не дошёл бы до воды и снова прятался бы на полпути
            bool isThirsty = Needs.SatietyData.LowSatiety && GetHarm() < _config.Warning;
            return isThirsty || _isParched() || IsRecovered() ? Finish(BTNodeState.Success) : _state = BTNodeState.Running;
        }

        // Ржавчина сходит сутками, поэтому пережидают только сам дождь
        private bool IsRecovered() {
            return Mathf.Max(_health.GetExposure(_settler, Harm.Cold), _health.GetExposure(_settler, Harm.Heat)) < Recovered &&
                   (_health.GetExposure(_settler, Harm.Rust) < _config.Warning || !_comfort.IsBadWeather(_settler));
        }

        private float GetHarm() {
            float rust = _comfort.IsBadWeather(_settler) ? _health.GetExposure(_settler, Harm.Rust) : 0f;
            return Mathf.Max(rust, _health.GetExposure(_settler, Harm.Cold), _health.GetExposure(_settler, Harm.Heat));
        }

        private bool TryPickPlace() => _comfort.TryFindPlace(_settler, out _place, out _, cell => !_comfort.IsHarmful(_settler, cell));

        private BTNodeState Finish(BTNodeState state) {
            IsActive = false;
            return _state = state;
        }

        public override void Reset() {
            IsActive = false;
        }
    }
}
