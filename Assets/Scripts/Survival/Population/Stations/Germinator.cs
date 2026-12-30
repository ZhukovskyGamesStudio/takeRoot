using System;
using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Растит нового поселенца из семян. Быстро растёт в тепле, на свету и политый, на холоде и сухим чахнет.
    // Считает только хост, клиенту рост не передаётся: город открыт лишь в соло
    [RequireComponent(typeof(CraftingStation), typeof(GridObject), typeof(Progress))]
    public class Germinator : MonoBehaviour, IStationProject {
        private const float ThirstyWater = 0.4f, WaterPerWork = 0.2f, WiltedHealth = 0.6f, HealingHours = 10f, WitheredTime = 30f;

        // От ростка до почти взрослого
        [SerializeField]
        private List<Sprite> _stages = new();

        [SerializeField]
        private Sprite _withered;

        // Земля в ящике выше его передней стенки
        [SerializeField]
        private Vector3 _sproutOffset = new(0.5f, 0.2f);

        private SpriteRenderer _sprout;
        private CraftingStation _station;
        private GridObject _grid;
        private ProgressData _progress;
        private PopulationConfig _config;
        private IPopulationService _population;
        private IClimateService _climate;
        private GameHours _time;
        private OrderSwitch[] _switches;
        private bool _isOrdered, _isThirsty;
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
            _config = ServiceLocator.Container.Single<IConfigsProvider>().Survival.Population;
            _population = ServiceLocator.Container.Single<IPopulationService>();
            _climate = ServiceLocator.Container.Single<IClimateService>();
            _time = new GameHours(ServiceLocator.Container.Single<IIngameTimeService>(), ServiceLocator.Container.Single<IConfigsProvider>());
            _switches = new[] {
                new OrderSwitch("прорастить ромашку", () => new RectInt(Cell, new Vector2Int(_grid.SizeX, _grid.SizeY)), GetState, () => !IsGrowing && (_isOrdered || _population.HasRoomFor(Race.Plants)), ToggleOrder, () => _isOrdered || IsGrowing, () => IsGrowing ? GetSpeed() > 0f : !_isOrdered || _station.HasRequired)
            };
            _hour = _time.Now;
            _sprout = CreateSprout(transform.Find("View").GetComponent<SpriteRenderer>());
            Show();
        }

        private SpriteRenderer CreateSprout(SpriteRenderer box) {
            SpriteRenderer sprout = new GameObject("Sprout").AddComponent<SpriteRenderer>();
            sprout.transform.SetParent(transform, false);
            sprout.transform.localPosition = _sproutOffset;
            sprout.sharedMaterial = box.sharedMaterial;
            sprout.sortingLayerID = box.sortingLayerID;
            sprout.sortingOrder = box.sortingOrder + 1;
            return sprout;
        }

        private void OnEnable() {
            ActiveObjects<Germinator>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<Germinator>.Remove(this);
        }

        // Считаем по игровым часам: перемотка времени растит так же, как обычный ход
        private void Update() {
            float hour = _time.Now;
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

        private string GetState() {
            if (!IsGrowing) {
                if (_isOrdered) {
                    return _station.HasRequired ? "сажают" : "нужны 3 семени и 4 земли";
                }

                return _witheredLeft > 0f ? "прошлый росток завял" : _population.HasRoomFor(Race.Plants) ? "можно посадить" : "нет места в поселении";
            }

            if (_water <= 0f) {
                return "сохнет, полейте";
            }

            if (Temperature < _config.GrowTemperatures.x) {
                return "мёрзнет, нужно тепло";
            }

            if (Temperature > _config.GrowTemperatures.w) {
                return "вянет от жары";
            }

            if (_climate.GetLight(Cell) < _config.FullLight * 0.3f) {
                return "темно, ждёт света";
            }

            return Growth >= 1f ? "ждёт места в поселении" : GetSpeed() < 0.5f ? "растёт медленно" : "растёт";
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
