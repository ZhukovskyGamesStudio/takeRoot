using System;
using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survival {
    // Растит нового поселенца из семян. Быстро растёт в тепле, на свету и политый, на холоде и сухим чахнет.
    // Считает только хост, второй игрок получает итог
    [RequireComponent(typeof(CraftingStation), typeof(GridObject), typeof(Progress))]
    public class Germinator : MonoBehaviour, IStationProject {
        private const float ThirstyWater = 0.4f, WaterPerWork = 0.2f, WiltedHealth = 0.6f, HealingHours = 10f, WitheredTime = 30f;

        // От ростка до почти взрослого
        [SerializeField]
        private List<Sprite> _stages = new();

        [SerializeField]
        private Sprite _withered;

        // Передняя стенка и плёнка поверх ростка
        [SerializeField]
        private Sprite _front;

        // Земля в ящике, считая от опоры рисунка
        [SerializeField]
        private Vector3 _sproutOffset = new(0f, 0.25f);

        private SpriteRenderer _sprout;
        private CraftingStation _station;
        private GridObject _grid;
        private ProgressData _progress;
        private PopulationConfig _config;
        private IPopulationService _population;
        private IClimateService _climate;
        private GameClock _time;
        private OrderSwitch[] _switches;
        private bool _isOrdered, _isThirsty, _isHost;
        private float _water, _health, _witheredLeft, _hour;

        public bool IsGrowing { get; private set; }

        // 0…1
        public float Growth { get; private set; }
        public float Water => _water;
        public float Health => _health;
        public IReadOnlyList<IHouseSwitch> Switches => _switches;
        public bool CanWork => IsGrowing ? _isThirsty : _isOrdered && _station.HasRequired;

        private Vector2Int Cell => Vector2Int.RoundToInt(transform.position);
        private float Temperature => _climate.GetTemperature(Cell);

        public void Work() {
            if (!IsGrowing) {
                _station.ConsumeRequired();
                IsGrowing = true;
                _isOrdered = false;
                Growth = 0f;
                _water = 0.8f;
                _health = 1f;
                return;
            }

            _water = Mathf.Min(1f, _water + WaterPerWork);
            _isThirsty = _water < 0.95f;
        }

        private void Awake() {
            _station = GetComponent<CraftingStation>();
            _grid = GetComponent<GridObject>();
            _progress = GetComponent<Progress>().ProgressData;
            _config = ServiceLocator.Container.Single<IConfigsProvider>().Get<PopulationConfig>();
            _population = ServiceLocator.Container.Single<IPopulationService>();
            _climate = ServiceLocator.Container.Single<IClimateService>();
            _time = ServiceLocator.Container.Single<GameClock>();
            _switches = new[] {
                new OrderSwitch("прорастить ромашку", () => new RectInt(Cell, new Vector2Int(_grid.SizeX, _grid.SizeY)), GetState, () => !IsGrowing && (_isOrdered || _population.HasRoomFor(Race.Plants)), ToggleOrder, () => _isOrdered || IsGrowing, () => IsGrowing ? GetSpeed() > 0f : !_isOrdered || _station.HasRequired, () => IsGrowing ? null : _config.SproutCost)
            };
            _isHost = ServiceLocator.Container.Single<INetworkService>().IsHost;
            _hour = _time.Hours;
            _sprout = CreateLayers(transform.Find("View").GetComponent<SpriteRenderer>());
            Show();
        }

        public void Write(SharedWriter writer) {
            writer.Write(_isOrdered);
            writer.Write(IsGrowing);
            writer.Write(_witheredLeft > 0f);
            writer.WriteRounded(Growth, 0.01f);
            writer.WriteRounded(_water, 0.02f);
            writer.WriteRounded(_health, 0.05f);
        }

        public void Read(SharedReader reader) {
            _isOrdered = reader.ReadBoolean();
            IsGrowing = reader.ReadBoolean();
            _witheredLeft = reader.ReadBoolean() ? WitheredTime : 0f;
            Growth = reader.ReadRounded(0.01f);
            _water = reader.ReadRounded(0.02f);
            _health = reader.ReadRounded(0.05f);
            Show();
        }

        // Росток стоит внутри ящика, а в глубине сцены ящик и росток — одна вещь
        private SpriteRenderer CreateLayers(SpriteRenderer back) {
            SpriteRenderer sprout = CreateLayer(back, "Sprout", 1);
            sprout.transform.localPosition = _sproutOffset;
            CreateLayer(back, "Front", 2).sprite = _front;
            back.gameObject.AddComponent<SortingGroup>().sortingOrder = back.sortingOrder;
            return sprout;
        }

        private static SpriteRenderer CreateLayer(SpriteRenderer back, string title, int order) {
            SpriteRenderer layer = new GameObject(title).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(back.transform, false);
            layer.sharedMaterial = back.sharedMaterial;
            layer.sortingLayerID = back.sortingLayerID;
            layer.sortingOrder = back.sortingOrder + order;
            return layer;
        }

        private void OnEnable() {
            ActiveObjects<Germinator>.Add(this);
            ActiveObjects<IHouseSwitch>.Add(_switches[0]);
        }

        private void OnDisable() {
            ActiveObjects<Germinator>.Remove(this);
            ActiveObjects<IHouseSwitch>.Remove(_switches[0]);
        }

        // Считаем по игровым часам: перемотка времени растит так же, как обычный ход
        private void Update() {
            if (!_isHost) {
                return;
            }

            float hour = _time.Hours;
            float passed = hour - _hour;
            if (passed < 0.03f && passed >= 0f) {
                return;
            }

            _hour = hour;
            if (IsGrowing) {
                Grow(Mathf.Clamp(passed, 0f, 1f));
            } else {
                _witheredLeft = Mathf.Max(0f, _witheredLeft - passed);
            }

            Show();
        }

        private void ToggleOrder() {
            _isOrdered = !_isOrdered;
            _station.SetRequired(_isOrdered ? _config.SproutCost : Array.Empty<ResourceData>());
        }

        private void Grow(float hours) {
            _water = Mathf.Max(0f, _water - hours / _config.DryHours);
            _isThirsty |= _water < ThirstyWater;
            bool isSuffering = _water <= 0f || Temperature < _config.GrowTemperatures.x || Temperature > _config.GrowTemperatures.w;
            _health = Mathf.Clamp01(_health + (isSuffering ? -hours / _config.WitherHours : hours / HealingHours));
            if (_health <= 0f) {
                IsGrowing = false;
                _witheredLeft = WitheredTime;
                return;
            }

            Growth = Mathf.Min(1f, Growth + hours * GetSpeed() / _config.GrowHours);
            if (Growth >= 1f && _population.HasRoomFor(Race.Plants)) {
                Vector2Int cell = Vector2Int.RoundToInt(_grid.GetNeighborFreeTile() ?? transform.position);
                if (_population.Spawn(Subrace.Chamomile, cell, SettlerOrigin.Grown) != null) {
                    IsGrowing = false;
                }
            }
        }

        // 1 — тепло, светло и мокро
        private float GetSpeed() {
            if (_water <= 0f) {
                return 0f;
            }

            Vector4 heat = _config.GrowTemperatures;
            float warmth = Mathf.Min(Mathf.InverseLerp(heat.x, heat.y, Temperature), Mathf.InverseLerp(heat.w, heat.z, Temperature));
            return warmth * Mathf.Clamp01(_climate.GetLight(Cell) / _config.FullLight);
        }

        // null — ничто не мешает
        private string GetState() {
            if (!IsGrowing) {
                if (_isOrdered) {
                    return _station.HasRequired ? "сажают" : "нужны семена";
                }

                return _witheredLeft > 0f ? "завял" : _population.HasRoomFor(Race.Plants) ? null : "нет места";
            }

            if (_water <= 0f) {
                return "сохнет";
            }

            if (Temperature < _config.GrowTemperatures.x) {
                return "мёрзнет";
            }

            if (Temperature > _config.GrowTemperatures.w) {
                return "слишком жарко";
            }

            if (_climate.GetLight(Cell) < _config.FullLight * 0.3f) {
                return "темно";
            }

            return Growth >= 1f ? "ждёт места" : GetSpeed() < 0.5f ? "медленно" : "растёт";
        }

        private void Show() {
            _progress.InfoViewEnabled = IsGrowing;
            _progress.Title = "росток";
            _progress.Needed = 100;
            _progress.Progress.Value = Mathf.RoundToInt(Growth * 100f);
            bool isWithered = !IsGrowing && _witheredLeft > 0f || IsGrowing && _health < WiltedHealth;
            _sprout.enabled = IsGrowing || isWithered;
            _sprout.sprite = isWithered && _withered != null ? _withered : _stages.Count == 0 ? null : _stages[Mathf.Min((int)(Growth * _stages.Count), _stages.Count - 1)];
        }
    }
}
