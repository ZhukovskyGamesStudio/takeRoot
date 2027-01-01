using AI.Node;
using AI;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Бегство и «затаиться». Никто не бросается в драку: увидел великана — в дом, на другой этаж, за дверь.
    // Тех, кем игрок управляет прямо, не трогаем: уводить медведя за собой — его решение
    public class Behavior_Shelter : BTNode {
        private const float CheckInterval = 0.3f, CalmDelay = 4f, RethinkInterval = 2.5f;

        private readonly AI.Settler _settler;
        private readonly IThreatService _threats;
        private readonly IShelterService _shelter;
        private readonly IMoodService _mood;
        private readonly IHealthService _health;
        private readonly MoodConfig _config;
        private float _nextCheck, _calmTime, _nextThink;
        private Vector2Int? _refuge;

        public bool IsHiding { get; private set; }

        public Behavior_Shelter(AI.Settler settler) {
            _settler = settler;
            _threats = ServiceLocator.Container.Single<IThreatService>();
            _shelter = ServiceLocator.Container.Single<IShelterService>();
            _mood = ServiceLocator.Container.Single<IMoodService>();
            _health = ServiceLocator.Container.Single<IHealthService>();
            _config = ServiceLocator.Container.Single<IConfigsProvider>().Get<MoodConfig>();
            // Не все считают дорогу в одном кадре
            _nextCheck = Time.time + Random.value * CheckInterval;
        }

        // Пора ли прятаться. Зовётся каждый кадр, но думает раз в треть секунды
        public bool ShouldHide() {
            if (Time.time < _nextCheck) {
                return IsHiding;
            }

            _nextCheck = Time.time + CheckInterval;
            if (_settler.Data.tactical.IsTactical) {
                return IsHiding = false;
            }

            bool isThreatened = _threats.GetThreat(_settler) != null;
            if (isThreatened) {
                _calmTime = Time.time + CalmDelay;
                if (!IsHiding) {
                    _mood.Remember(_settler, "испугался великана", -5f, 4f);
                }
            }

            // Однажды в ледяной мастерской просидели тревогу до смертельного холода: кого не видят, тот идёт греться
            bool isFreezing = _health.GetExposure(_settler, Harm.Cold) >= _config.Severe;
            bool isAlarm = _shelter.IsAlarm.Value && !_settler.Data.needs.Value.SatietyData.LowSatiety && !isFreezing;
            return IsHiding = isAlarm || Time.time < _calmTime;
        }

        public bool IsPanicking => IsHiding && Time.time < _calmTime;

        public override BTNodeState Evaluate() {
            if (Time.time >= _nextThink && !_settler.Mover.IsMoving) {
                _nextThink = Time.time + RethinkInterval * Random.Range(0.8f, 1.2f);
                // Дошедший до подвала идёт в свой угол, а не встаёт со всеми у лестницы
                _refuge = _shelter.IsSheltered(_settler) ? _refuge : _shelter.FindRefuge(_settler);
            }

            if (_refuge is not { } refuge) {
                _settler.Data.HasMovePos = false;
                return _state = BTNodeState.Running;
            }

            _settler.Data.curMovePos = new Vector3(refuge.x, refuge.y);
            _settler.Data.HasMovePos = true;
            if (_settler.Mover.IsAtPosition(refuge)) {
                _refuge = null;
                return _state = BTNodeState.Running;
            }

            _settler.Mover.MoveTo(refuge);
            return _state = BTNodeState.Running;
        }

        public override void Reset() {
            base.Reset();
            _refuge = null;
            _nextThink = 0f;
        }
    }
}
