using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Бак: пока водопровод жив, наполняется из него, под открытым небом собирает дождь и снег. В мороз вода замерзает,
    // поэтому на зиму ему нужно тёплое место. Поит кулеры и грядки и держит воду в кранах дома. Сколько в нём воды, считает хост
    public class WaterTank : MonoBehaviour, IServicedFurniture, ISharedBuilding {
        private const float Interval = 1f, FreezingPoint = -1f, SharedStep = 0.1f;

        [SerializeField]
        private float _capacity = 280f;

        [SerializeField]
        [Tooltip("В игровой час")]
        private float _fromPipes = 40f, _fromRain = 25f;

        private Progress _progress;
        private GameClock _clock;
        private IHomeGridService _home;
        private IRoomService _rooms;
        private IClimateService _climate;
        private IWeatherService _weather;
        private ICityDecayService _city;
        private Vector2Int _cell;
        private float _amount, _nextTime;
        private bool _isFrozen, _isFeeding, _isHost;

        // Замёрзшая не в счёт
        public float Water => _isFrozen ? 0f : _amount;
        // Вместе с замёрзшей: оттает — пригодится
        public float Stored => _amount;
        public float Capacity => _capacity;
        public bool HasWater => _amount >= 1f && !_isFrozen;

        public void Take(float amount) {
            _amount = Mathf.Max(0f, _amount - amount);
            Show();
        }

        public void Write(SharedWriter writer) {
            writer.Write(_isFrozen);
            // Вниз: меньше единицы — бак пуст
            writer.Write((short)Mathf.FloorToInt(_amount / SharedStep));
        }

        public void Read(SharedReader reader) {
            _isFrozen = reader.ReadBoolean();
            _amount = reader.ReadInt16() * SharedStep;
            Show();
        }

        private void Awake() {
            _isHost = ServiceLocator.Container.Single<INetworkService>().IsHost;
            _progress = GetComponent<Progress>();
            _clock = ServiceLocator.Container.Single<GameClock>();
            _home = ServiceLocator.Container.Single<IHomeGridService>();
            _rooms = ServiceLocator.Container.Single<IRoomService>();
            _climate = ServiceLocator.Container.Single<IClimateService>();
            _weather = ServiceLocator.Container.Single<IWeatherService>();
            _city = ServiceLocator.Container.Single<ICityDecayService>();
        }

        private void Start() {
            _cell = Vector2Int.RoundToInt(transform.position);
            Show();
        }

        private void OnEnable() {
            ActiveObjects<WaterTank>.Add(this);
            ActiveObjects<ISharedBuilding>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<WaterTank>.Remove(this);
            ActiveObjects<ISharedBuilding>.Remove(this);
        }

        private void Update() {
            if (Time.time < _nextTime) {
                return;
            }

            _nextTime = Time.time + Interval;
            if (_isHost) {
                Fill();
            }

            if (HasWater != _isFeeding) {
                Feed(HasWater);
            }
        }

        private void Fill() {
            _isFrozen = _climate.GetTemperature(_cell) < FreezingPoint;
            float income = 0f;
            if (_city.IsRunning(NetworkKind.ColdWater) && _home.FindHouse(_cell) != null) {
                income += _fromPipes;
            }

            if (_rooms.Get(_cell).IsOutdoors && _weather.Weather.Value.IsWet()) {
                income += _fromRain;
            }

            _amount = Mathf.Min(_capacity, _amount + income * _clock.ToHours(Interval));
            Show();
        }

        private void OnDestroy() {
            if (_isFeeding && gameObject.scene.isLoaded) {
                Feed(false);
            }
        }

        private void Feed(bool isOn) {
            _isFeeding = isOn;
            _home.SetOwnSource(_cell, NetworkKind.ColdWater, this, isOn);
        }

        private void Show() {
            _progress.ProgressData.Title = _isFrozen ? "вода замёрзла" : "вода";
            _progress.ProgressData.Needed = Mathf.RoundToInt(_capacity);
            _progress.ProgressData.Progress.Value = Mathf.RoundToInt(_amount);
        }
    }
}
