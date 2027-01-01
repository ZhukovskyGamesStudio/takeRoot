using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Постройка, которая греет, холодит, увлажняет или светит, пока включена. Включают и выключают её поселенцы, как автомат в щитке.
    // Работает ли она, решает хост, второй игрок только показывает
    public class Appliance : MonoBehaviour, IApplianceSource, IHouseSwitch, IPowerConsumer, IServicedFurniture, ISharedBuilding {
        private const float CheckInterval = 0.5f;

        [Header("Климат, единицы как в IClimateSource")]
        [SerializeField]
        private float _heat;

        [SerializeField]
        private float _moisture;

        [SerializeField]
        [Range(0f, 1f)]
        private float _light;

        [Header("Сколько берёт тока, 0 — ток не нужен")]
        [SerializeField]
        private float _load;

        [Header("Рисунок")]
        [SerializeField]
        private SpriteRenderer _view;

        [SerializeField]
        private Sprite _offSprite;

        [SerializeField]
        [Tooltip("Если кадров несколько, они сменяют друг друга")]
        private Sprite[] _onSprites;

        [SerializeField]
        private float _frameTime = 0.12f;

        [SerializeField]
        [Tooltip("Рисуется поверх, пока работает: огонь или экран")]
        private Sprite _overlay;

        [SerializeField]
        private Color _glowColor = Color.white;

        [SerializeField]
        [Tooltip("0 — комнату не освещает")]
        private float _glowRadius;

        private IReadOnlyList<IHouseSwitch> _switches;
        private GridObject _grid;
        private CommandTarget _target;
        private IHomeGridService _home;
        private GameObject _glow;
        private float _nextCheckTime;
        private bool _hasPower;

        public Vector2Int Cell { get; private set; }
        public bool IsOn { get; private set; } = true;
        public bool IsWorking { get; private set; }

        public virtual float Heat => IsWorking ? _heat : 0f;
        public virtual float Moisture => IsWorking ? _moisture : 0f;
        public float Light => IsWorking ? _light : 0f;
        public float Load => IsWorking ? _load : 0f;

        public virtual string NameKey => "выключатель";

        // В карточке комнаты: «печка +6»
        string INamedClimateSource.NameKey => _target.Data.MainInfoData.Name;
        public string StateKey => !IsOn ? "выключено" : IsWorking ? WorkingKey : _load > 0f && !_hasPower ? "нет тока" : IdleKey;
        public int Number => 0;
        public Vector2Int Place => Cell;
        public IReadOnlyList<Vector2Int> StandingCells => _grid.GetFreeNeighbors().Select(p => Vector2Int.RoundToInt(p)).ToList();
        public bool IsLive => IsWorking;

        protected virtual string WorkingKey => "работает";
        protected virtual string IdleKey => "ждёт";
        protected IHomeGridService Home => _home ??= ServiceLocator.Container.Single<IHomeGridService>();

        // Есть ли работа помимо тока: топливо и холод в комнате у печки
        protected virtual bool CanWork => true;
        protected bool IsHost { get; private set; }

        public virtual void Write(SharedWriter writer) {
            writer.Write(IsOn);
            writer.Write(IsWorking);
            writer.Write(_hasPower);
        }

        public virtual void Read(SharedReader reader) {
            IsOn = reader.ReadBoolean();
            IsWorking = reader.ReadBoolean();
            _hasPower = reader.ReadBoolean();
            Show();
        }

        public void Switch() {
            IsOn = !IsOn;
            Refresh();
        }

        protected virtual void Awake() {
            IsHost = ServiceLocator.Container.Single<INetworkService>().IsHost;
            _grid = GetComponent<GridObject>();
            _target = GetComponent<CommandTarget>();
            _switches = new IHouseSwitch[] { this };
            CreateGlow();
        }

        protected virtual void Start() {
            Cell = Vector2Int.RoundToInt(transform.position);
            if (!TryGetComponent(out HouseTap tap)) {
                tap = gameObject.AddComponent<HouseTap>();
            }

            tap.Init(_switches);
            Refresh();
        }

        protected virtual void OnEnable() {
            ActiveObjects<IClimateSource>.Add(this);
            ActiveObjects<IPowerConsumer>.Add(this);
            ActiveObjects<ISharedBuilding>.Add(this);
        }

        protected virtual void OnDisable() {
            ActiveObjects<IClimateSource>.Remove(this);
            ActiveObjects<IPowerConsumer>.Remove(this);
            ActiveObjects<ISharedBuilding>.Remove(this);
        }

        protected virtual void Update() {
            if (Time.time >= _nextCheckTime) {
                Refresh();
            }

            if (IsWorking && _onSprites.Length > 1) {
                _view.sprite = _onSprites[(int)(Time.time / _frameTime) % _onSprites.Length];
            }
        }

        protected void Refresh() {
            _nextCheckTime = Time.time + CheckInterval;
            if (IsHost) {
                _hasPower = _load <= 0f || Home.HasPower(Cell);
                IsWorking = IsOn && _hasPower && CanWork;
            }

            Show();
        }

        private void Show() {
            Sprite sprite = IsWorking && _onSprites.Length > 0 ? _onSprites[0] : _offSprite;
            if (sprite != null && (!IsWorking || _onSprites.Length < 2)) {
                _view.sprite = sprite;
            }

            if (_glow != null) {
                _glow.SetActive(IsWorking);
            }
        }

        private void CreateGlow() {
            if (_overlay == null && _glowRadius < 1f) {
                return;
            }

            _glow = new GameObject("Glow");
            _glow.SetActive(false);
            _glow.transform.SetParent(_view.transform, false);
            if (_overlay != null) {
                SpriteRenderer overlay = _glow.AddComponent<SpriteRenderer>();
                overlay.sprite = _overlay;
                overlay.sharedMaterial = _view.sharedMaterial;
                overlay.sortingLayerID = _view.sortingLayerID;
                // На волос ближе прибора: поверх него, но не поверх того, что стоит перед ним
                _glow.transform.localPosition = Vector3.down * 0.005f;
                overlay.sortingOrder = _view.sortingOrder;
                overlay.spriteSortPoint = _view.spriteSortPoint;
            }

            if (_glowRadius >= 1f) {
                _glow.AddComponent<LightSource>().Init(_glowColor, _glowRadius);
            }
        }
    }
}
