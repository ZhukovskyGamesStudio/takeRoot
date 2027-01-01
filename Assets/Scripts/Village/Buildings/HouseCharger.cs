using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Батарея и зарядная стойка копят ток из дома: в перебой роботы доедают накопленное
    [RequireComponent(typeof(ElectricityLevel))]
    public class HouseCharger : MonoBehaviour, IPowerConsumer {
        private const float Interval = 1f;

        [SerializeField]
        [Tooltip("Заряда в игровой час")]
        private float _perHour = 40f;

        [SerializeField]
        private float _load = 2f;

        private ElectricityLevel _level;
        private IHomeGridService _home;
        private GameClock _clock;
        private float _nextTime;
        private bool _isCharging;

        public Vector2Int Cell => Vector2Int.RoundToInt(transform.position);
        public float Load => _isCharging ? _load : 0f;

        private void Awake() {
            _level = GetComponent<ElectricityLevel>();
            _home = ServiceLocator.Container.Single<IHomeGridService>();
            _clock = ServiceLocator.Container.Single<GameClock>();
        }

        private void OnEnable() {
            ActiveObjects<IPowerConsumer>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<IPowerConsumer>.Remove(this);
        }

        private void Update() {
            if (Time.time < _nextTime) {
                return;
            }

            _nextTime = Time.time + Interval;
            _isCharging = _level.IsHost && !_level.EnoughElectricity && _home.HasPower(Cell);
            if (_isCharging) {
                _level.ChangeElecticity(_perHour * _clock.ToHours(Interval));
            }
        }
    }
}
