using System.Collections.Generic;
using System.Linq;
using GameResources;
using UnityEngine;

namespace Survival {
    // Артефакты: рождаются у аномалий, особенно после странных погод, и меняют комнату, где лежат.
    // Польза у каждого своя, и цена тоже: уголёк сушит и мешает спать, капля разводит сырость, искра не даёт уснуть, бусина усыпляет за работой
    public class ArtifactService : IService, IUpdatable, IThoughtSource {
        private const string BornKey = "artifact born";
        private const float Interval = 2f;
        private const int FirstStrangeWeather = 100;

        private readonly AnomalyConfig _config;
        private readonly IUpdateService _update;
        private readonly IAnomalyService _anomalies;
        private readonly IWeatherService _weather;
        private readonly IRoomService _rooms;
        private readonly IResourceManager _resources;
        private readonly IStorageService _storages;
        private readonly IGridService _grid;
        private readonly IConfigsProvider _configs;
        private readonly DangerClock _clock;
        private readonly DangerNews _news;
        private readonly ISharingService _sharing;
        private readonly bool _isHost;

        private readonly List<PointSource> _sources = new();
        private readonly Dictionary<Room, Dictionary<ResourceType, float>> _byRoom = new();
        private float _nextTick, _nextBirth;
        private bool _wasStrange;

        public ArtifactService(AnomalyConfig config, IUpdateService update, INetworkService network, IAnomalyService anomalies, IWeatherService weather, IRoomService rooms,
            IMoodService mood, IResourceManager resources, IStorageService storages, IGridService grid, IConfigsProvider configs, DangerClock clock, DangerNews news, ISharingService sharing) {
            _sharing = sharing;
            _isHost = network.IsHost;
            _config = config;
            _update = update;
            _anomalies = anomalies;
            _weather = weather;
            _rooms = rooms;
            _resources = resources;
            _storages = storages;
            _grid = grid;
            _configs = configs;
            _clock = clock;
            _news = news;
            _nextBirth = config.ArtifactEveryDays * 24f * Random.Range(0.6f, 1f);
            mood.AddSource(this);
            storages.AddTaboo((type, storage) => IsChilling(type, Vector2Int.RoundToInt(storage.transform.position)));
            _sharing.Listen(BornKey, r => HideAmount(r.ReadCell(), (ResourceType)r.ReadInt32()));
            _update.Register(this);
        }

        public void Update() {
            if (Time.time < _nextTick) {
                return;
            }

            _nextTick = Time.time + Interval;
            if (_isHost) {
                GiveBirth();
            }

            FindArtifacts();
        }

        private void GiveBirth() {
            bool isStrange = (int)_weather.Weather.Value >= FirstStrangeWeather;
            bool isAfterStrange = _wasStrange && !isStrange;
            _wasStrange = isStrange;
            if (!isAfterStrange && _clock.Now < _nextBirth) {
                return;
            }

            if (!isAfterStrange) {
                _nextBirth = _clock.Now + _config.ArtifactEveryDays * 24f * Random.Range(0.8f, 1.2f);
            }

            if (TrySpawn() is { } place) {
                _news.TellAt(place, "Отнесите находку в комнату, где она нужнее", NotificationType.Info, isAfterStrange ? "После странной погоды у аномалии что-то появилось" : "У одной из аномалий что-то блестит");
            }
        }

        public Vector2Int? TrySpawn(Anomaly at = null) {
            if (_anomalies.Anomalies.Count == 0 || at == null && _resources.ResourcesOnGround.Count(r => IsArtifact(r.Type)) >= _config.MaxLying) {
                return null;
            }

            Anomaly anomaly = at ?? _anomalies.Anomalies[Random.Range(0, _anomalies.Anomalies.Count)];
            ResourceType type = AnomalyConfig.GetArtifact(anomaly.Type);
            if (_configs.Get<ResourcesConfig>().ResourcesPrefabs.All(p => p.Type != type)) {
                return null;
            }

            // Внутри круга: за находкой надо сунуться
            for (int i = 0; i < 30; i++) {
                Vector2Int cell = anomaly.Center + Vector2Int.RoundToInt(Random.insideUnitCircle * anomaly.Radius);
                if (anomaly.Contains(cell) && !_grid.IsOccupiedPos(cell.x, cell.y)) {
                    _resources.SpawnResource(new Vector3(cell.x, cell.y), type, 1);
                    HideAmount(cell, type);
                    _sharing.Tell(BornKey, w => {
                        w.Write(cell);
                        w.Write((int)type);
                    });
                    return cell;
                }
            }

            return null;
        }

        // Находка всегда одна, а цифру над ней рвал бы дрожащий воздух
        private static void HideAmount(Vector2Int cell, ResourceType type) {
            foreach (Resource artifact in ActiveObjects<Resource>.All.Where(r => r.Type == type && Vector2Int.RoundToInt(r.transform.position) == cell)) {
                artifact.GetComponentInChildren<TMPro.TextMeshPro>().enabled = false;
            }
        }

        private static bool IsArtifact(ResourceType type) => type is ResourceType.ArtifactEmber or ResourceType.ArtifactFrost or ResourceType.ArtifactGlow or ResourceType.ArtifactCalm;

        // Однажды студень сам принесли в спальню растений, и среди зимы там стало минус тринадцать при горящей печке
        public bool IsChilling(ResourceType type, Vector2Int cell) {
            if (type != ResourceType.ArtifactFrost || _weather.Season.Value == Season.Summer) {
                return false;
            }

            Room room = _rooms.Get(cell);
            return !room.IsOutdoors && ActiveObjects<Bed>.All.Any(b => b.Race == Race.Plants && _rooms.Get(Vector2Int.RoundToInt(b.transform.position)) == room);
        }

        private void FindArtifacts() {
            foreach (PointSource source in _sources) {
                source.Disable();
            }

            _sources.Clear();
            _byRoom.Clear();
            foreach (Resource resource in _resources.ResourcesOnGround) {
                if (IsArtifact(resource.Type)) {
                    Add(resource.Type, Vector2Int.RoundToInt(resource.transform.position), _config.OnFloor);
                }
            }

            foreach (Storage storage in _storages.Storages) {
                foreach (ResourceData slot in storage.StorageData.Resources) {
                    if (slot.Amount > 0 && IsArtifact(slot.ResourceType)) {
                        Add(slot.ResourceType, Vector2Int.RoundToInt(storage.transform.position), 1f);
                    }
                }
            }
        }

        // Два одинаковых в комнате сильнее не действуют: выгоднее разнести
        private void Add(ResourceType type, Vector2Int cell, float power) {
            Room room = _rooms.Get(cell);
            if (room.IsOutdoors) {
                return;
            }

            if (!_byRoom.TryGetValue(room, out Dictionary<ResourceType, float> artifacts)) {
                _byRoom[room] = artifacts = new Dictionary<ResourceType, float>();
            }

            if (artifacts.TryGetValue(type, out float known) && known >= power) {
                return;
            }

            artifacts[type] = power;
            PointSource source = type switch {
                ResourceType.ArtifactEmber => new NamedPointSource { NameKey = type.GetNameKey(), Heat = _config.EmberHeat * power, Moisture = _config.EmberMoisture * power },
                ResourceType.ArtifactFrost => new NamedPointSource { NameKey = type.GetNameKey(), Heat = _config.FrostHeat * power, Moisture = _config.FrostMoisture * power },
                ResourceType.ArtifactGlow => new PointSource { Light = _config.GlowLight * power },
                _ => null
            };
            if (source != null) {
                source.Cell = cell;
                source.Enable();
                _sources.Add(source);
            }
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            if (_byRoom.Count == 0 || !_byRoom.TryGetValue(_rooms.Get(settler.PosOnGrid), out Dictionary<ResourceType, float> artifacts)) {
                return;
            }

            bool isAsleep = settler.Data.needs.Value.Energy.isSleeping;
            foreach ((ResourceType type, float power) in artifacts) {
                (string key, float value) = type switch {
                    ResourceType.ArtifactEmber => isAsleep ? ("снится пожар", -6f) : ("уголёк греет душу", 3f),
                    ResourceType.ArtifactFrost => isAsleep ? ("снится лёд", -4f) : ("капля приятно холодит", 3f),
                    ResourceType.ArtifactGlow => isAsleep ? ("искра мешает спать", -8f) : ("искра подмигивает", 4f),
                    _ => ("бусина успокаивает", 10f)
                };
                thoughts.Add(new Thought { Key = key, Value = Mathf.Round(value * power) });
            }
        }

        public void Dispose() {
            foreach (PointSource source in _sources) {
                source.Disable();
            }

            _update.Unregister(this);
        }
    }
}
