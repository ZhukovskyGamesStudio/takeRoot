using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Печка: горит, пока есть топливо, и сама прикрывает заслонку, когда в комнате тепло. Топливо подносят поселенцы
    public class Burner : Appliance, IResourceSwitch {
        [Serializable]
        private class Fuel {
            public ResourceType Type;

            // На сколько игровых часов хватает одной штуки
            public float Hours;
        }

        [Header("Топливо, лучшее первым")]
        [SerializeField]
        private List<Fuel> _fuels = new();

        [SerializeField]
        private float _capacityHours = 24f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Когда осталось меньше этой доли, поселенцы несут ещё")]
        private float _lowThreshold = 0.4f;

        [SerializeField]
        [Tooltip("Выше этой температуры топливо бережётся. 0 — горит всегда")]
        private float _enoughWarmth;

        // Чтобы заслонка не дёргалась на границе
        private const float Hysteresis = 1.5f;

        private List<ResourceData> _resources;
        private Progress _progress;
        private GameClock _clock;
        private IClimateService _climate;
        private IRoomService _rooms;
        private GridObject _gridObject;
        private bool _isWarmEnough, _wasLit;

        // Топливо и холод второму игроку передаются десятыми долями часа
        private const float SharedStep = 0.1f;

        public float HoursLeft { get; private set; }

        // Огня осталось всего ничего, а в комнате без него замёрзнут
        private const float DyingHours = 4f;

        public static bool IsAnyDying => ActiveObjects<Burner>.All.Any(b => b.NeedsFuel && b.IsDying);
        public bool IsDying => HoursLeft < DyingHours && _enoughWarmth > 0f && !_isWarmEnough;

        // Сколько часов в комнате холодно, а огня нет. Только что построенная печка ещё не погасла
        public float HoursCold { get; private set; }

        // Кто уже несёт топливо: второй не нужен
        public AI.Settler Stoker { get; set; }

        public bool NeedsFuel => IsOn && Stoker == null && HoursLeft < _capacityHours * _lowThreshold;
        public IEnumerable<ResourceType> Fuels => _fuels.Select(f => f.Type);
        public IReadOnlyList<ResourceData> Resources => _resources ??= _fuels.Select(f => new ResourceData { ResourceType = f.Type, Amount = 0 }).ToList();

        public override string NameKey => "топка";
        protected override string WorkingKey => "горит";
        protected override string IdleKey => HoursLeft <= 0f ? "нет топлива" : "тепло, огонь прикрыт";
        protected override bool CanWork => HoursLeft > 0f && !_isWarmEnough;

        // Во сколько раз быстрее обычного уходит топливо
        protected virtual float BurnRate => 1f;

        public Vector3? GetReachablePos(IMovable mover) => _gridObject.GetNeighborFreeTile(p => mover.HasPath(p));

        public int GetMissingAmount(ResourceType type) {
            float hours = GetHours(type);
            return hours <= 0f ? 0 : Mathf.Max(1, Mathf.FloorToInt((_capacityHours - HoursLeft) / hours));
        }

        // На сколько часов хватит всех этих запасов
        public float CountHours(IReadOnlyDictionary<ResourceType, int> stock) => _fuels.Sum(f => stock.TryGetValue(f.Type, out int amount) ? amount * f.Hours : 0f);

        public void AddFuel(ResourceType type, int amount) {
            HoursLeft = Mathf.Min(_capacityHours, HoursLeft + GetHours(type) * amount);
            ShowFuel();
            Refresh();
        }

        public override void Write(SharedWriter writer) {
            base.Write(writer);
            writer.Write(_isWarmEnough);
            // Вверх, как и на полоске: почти погасшая печка ещё не погасла
            writer.Write((short)Mathf.CeilToInt(HoursLeft / SharedStep));
            writer.WriteRounded(HoursCold, SharedStep);
        }

        public override void Read(SharedReader reader) {
            base.Read(reader);
            _isWarmEnough = reader.ReadBoolean();
            HoursLeft = reader.ReadInt16() * SharedStep;
            HoursCold = reader.ReadRounded(SharedStep);
            ShowFuel();
        }

        protected override void Awake() {
            base.Awake();
            _progress = GetComponent<Progress>();
            _gridObject = GetComponent<GridObject>();
            _clock = ServiceLocator.Container.Single<GameClock>();
            _climate = ServiceLocator.Container.Single<IClimateService>();
            _rooms = ServiceLocator.Container.Single<IRoomService>();
        }

        protected override void Start() {
            base.Start();
            ShowFuel();
        }

        protected override void OnEnable() {
            base.OnEnable();
            ActiveObjects<Burner>.Add(this);
        }

        protected override void OnDisable() {
            base.OnDisable();
            ActiveObjects<Burner>.Remove(this);
        }

        protected override void Update() {
            if (!IsHost) {
                base.Update();
                return;
            }

            if (_enoughWarmth > 0f) {
                // По комнате, а не по своей клетке: у самой печки жарко, даже когда в комнате зябко
                float temperature = _climate.GetTemperature(_rooms.Get(Cell));
                _isWarmEnough = temperature > _enoughWarmth + (_isWarmEnough ? -Hysteresis : 0f);
            }

            base.Update();
            if (IsWorking) {
                HoursLeft = Mathf.Max(0f, HoursLeft - _clock.ToHours(Time.deltaTime) * BurnRate);
                ShowFuel();
            }

            _wasLit |= HoursLeft > 0f;
            HoursCold = _wasLit && IsOn && HoursLeft <= 0f && !_isWarmEnough && _enoughWarmth > 0f ? HoursCold + _clock.ToHours(Time.deltaTime) : 0f;
        }

        private float GetHours(ResourceType type) => _fuels.Find(f => f.Type == type)?.Hours ?? 0f;

        private void ShowFuel() {
            _progress.ProgressData.Needed = Mathf.RoundToInt(_capacityHours);
            int hours = Mathf.CeilToInt(HoursLeft);
            if (_progress.ProgressData.Progress.Value != hours) {
                _progress.ProgressData.Progress.Value = hours;
            }
        }
    }
}
