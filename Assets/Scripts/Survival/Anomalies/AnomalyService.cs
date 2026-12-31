using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Survival {
    // Аномалии стоят всю партию. Решает хост; клиенту их передадут вместе с районом
    public class AnomalyService : IAnomalyService, IUpdatable {
        private const string HouseFloors = "HouseFloors";
        private const float CommonFloorCells = 2f;
        private const float Interval = 0.5f, StartDelay = 2f, FlashTime = 0.25f;

        private readonly AnomalyConfig _config;
        private readonly DistrictPlan _plan;
        private readonly IUpdateService _update;
        private readonly IRoomService _rooms;
        private readonly IGridService _grid;
        private readonly GiantMap _map;
        private readonly DangerNews _news;
        private readonly AnomalyEffects _effects;
        private readonly DenService _den;
        private readonly IFogOfWarService _fog;
        private readonly float _startTime;
        private readonly List<Rect> _roofs = new();

        private readonly Dictionary<Anomaly, AnomalyView> _views = new();
        private readonly List<PointSource> _sources = new();
        private readonly List<(Anomaly anomaly, float phase)> _electras = new();
        private List<Anomaly> _anomalies = new();
        private float _nextTick;
        private bool _isPlaced;

        public IReadOnlyList<Anomaly> Anomalies => _anomalies;
        public event Action<Anomaly> Discovered;

        public AnomalyService(AnomalyConfig config, DistrictPlan plan, IUpdateService update, INetworkService network, IRoomService rooms, IGridService grid, GiantMap map,
            DangerNews news, AnomalyEffects effects, DenService den, IFogOfWarService fog) {
            _config = config;
            _plan = plan;
            _update = update;
            _rooms = rooms;
            _grid = grid;
            _map = map;
            _news = news;
            _effects = effects;
            _den = den;
            _fog = fog;
            _startTime = Time.time + StartDelay;
            if (network.IsHost) {
                _update.Register(this);
            }
        }

        public Anomaly Get(Vector2Int cell) => AnomalyEffects.Find(_anomalies, cell);

        public string GetName(AnomalyType type) => type switch {
            AnomalyType.Scorcher => "Жарка",
            AnomalyType.Jelly => "Студень",
            AnomalyType.Electra => "Электра",
            _ => "Зыбь"
        };

        public string GetDescription(AnomalyType type) => type switch {
            AnomalyType.Scorcher => "Греет всю комнату, а в середине обжигает. Зимой рядом с ней тепло",
            AnomalyType.Jelly => "Тянет холодом и сыростью, ноги вязнут. Рядом прохладно и летом",
            AnomalyType.Electra => "Копит заряд и бьёт током. Роботы рядом быстро заряжаются",
            _ => "Время здесь тянется втрое медленнее: и шаги, и голод"
        };

        public void Update() {
            if (Time.time < _startTime) {
                return;
            }

            if (!_isPlaced) {
                _isPlaced = true;
                Place();
            }

            UpdateElectras();
            if (Time.time < _nextTick) {
                return;
            }

            _nextTick = Time.time + Interval;
            _effects.Apply(_anomalies, Interval);
            Discover();
            UpdateVisibility();
        }

        // Пока под крышу не заглянули, аномалию выдаёт только свет в окнах
        private void UpdateVisibility() {
            _roofs.Clear();
            _roofs.AddRange(_fog.OpaqueRoofs);
            foreach ((Anomaly anomaly, AnomalyView view) in _views) {
                view.SetVisible(_roofs.Any(r => r.Contains(anomaly.Center)), anomaly.IsKnown);
            }
        }

        private void Place() {
            if (_plan == null) {
                return;
            }

            _anomalies = new AnomalyPlacer(_config, _plan, _rooms, _map, _grid, _den.Den).Place();
            foreach (Anomaly anomaly in _anomalies) {
                AnomalyView view = _views[anomaly] = AnomalyView.Create(anomaly, _config);
                if (anomaly.Type == AnomalyType.Scorcher) {
                    SetFloor(view, anomaly.Center);
                }

                if (anomaly.Type == AnomalyType.Electra) {
                    view.gameObject.AddComponent<ElectraCharging>().Init(anomaly, _config.ElectraChargeSpeed);
                    _electras.Add((anomaly, UnityEngine.Random.value * _config.ElectraPeriod));
                }

                AddSource(anomaly);
                _map.SetHazard(GetCells(anomaly));
            }
        }

        private void AddSource(Anomaly anomaly) {
            PointSource source = anomaly.Type switch {
                AnomalyType.Scorcher => new PointSource { Heat = _config.ScorcherHeat, Light = _config.ScorcherLight },
                AnomalyType.Jelly => new PointSource { Heat = _config.JellyHeat, Moisture = _config.JellyMoisture },
                AnomalyType.Electra => new PointSource { Light = _config.ElectraLight },
                _ => null
            };
            if (source != null) {
                source.Cell = anomaly.Center;
                source.Enable();
                _sources.Add(source);
            }
        }

        private static IEnumerable<Vector2Int> GetCells(Anomaly anomaly) {
            int reach = Mathf.CeilToInt(anomaly.Radius);
            return new RectInt(anomaly.Center - Vector2Int.one * reach, Vector2Int.one * (reach * 2 + 1)).GetCells().Where(c => anomaly.Contains(c));
        }

        private void UpdateElectras() {
            for (int i = 0; i < _electras.Count; i++) {
                (Anomaly anomaly, float phase) = _electras[i];
                float next = phase + Time.deltaTime;
                if (next >= _config.ElectraPeriod) {
                    next = 0f;
                    _effects.Discharge(anomaly);
                }

                _electras[i] = (anomaly, next);
                bool isFlash = next < FlashTime;
                _views[anomaly].SetCharge(isFlash ? 1f : Mathf.Min(0.95f, next / _config.ElectraPeriod));
            }
        }

        // У части домов пол свой, у остальных общий: его рисунок тянется по всей клетке города
        private void SetFloor(AnomalyView view, Vector2Int cell) {
            Sprite floor = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).Where(t => t.name == HouseFloors).Select(t => t.GetSprite((Vector3Int)cell)).FirstOrDefault(s => s != null);
            if (floor != null) {
                view.SetFloor(floor.texture, Vector2.one / 2f, 1f);
            } else if (!_rooms.Get(cell).IsOutdoors) {
                view.SetFloor(_config.CommonFloor, cell, CommonFloorCells);
            }
        }

        private void Discover() {
            foreach (Anomaly anomaly in _anomalies) {
                if (anomaly.IsKnown || !ActiveObjects<AI.Settler>.All.Any(s => s.Mover != null && Notices(s, anomaly))) {
                    continue;
                }

                anomaly.IsKnown = true;
                PathHazards.Set(anomaly, GetCells(anomaly));
                _news.TellAt(anomaly.Center, GetDescription(anomaly.Type), NotificationType.Warning, "Аномалия «{0}»", Localization.Get(GetName(anomaly.Type)));
                Discovered?.Invoke(anomaly);
            }
        }

        // Стены видит только карта земли, а в подвалах и наверху хватает близости
        private bool Notices(AI.Settler settler, Anomaly anomaly) {
            return Vector2Int.Distance(settler.PosOnGrid, anomaly.Center) <= _config.NoticeRadius && _map.CanSee(settler.PosOnGrid, anomaly.Center);
        }

        public void Dispose() {
            foreach (PointSource source in _sources) {
                source.Disable();
            }

            _update.Unregister(this);
        }
    }
}
