using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    public class CrowdService : ICrowdService, IUpdatable {
        private const string CrowdKey = "crowd", PassedKey = "crowd passed";
        private const float StartDelay = 2f, DropInterval = 6f, SideOfRoad = 2f, DelayBetween = 0.9f;

        private readonly CrowdConfig _config;
        private readonly IUpdateService _update;
        private readonly INetworkService _network;
        private readonly INoiseService _noise;
        private readonly IThreatService _threats;
        private readonly IResourceManager _resources;
        private readonly IConfigsProvider _configs;
        private readonly IGridService _grid;
        private readonly GiantMap _map;
        private readonly DangerClock _clock;
        private readonly DangerNews _news;
        private readonly StickyNotification _passing;
        private readonly CrowdSenses _senses;
        private readonly CrowdRoads _roads;
        private readonly ISharingService _sharing;
        private readonly bool _isHost;
        private readonly AI.Zombie _prefab;

        private readonly List<MadHuman> _crowd = new(), _loners = new();
        private readonly float _startTime;
        private List<Vector2Int> _habitPlaces;
        private float _arrival, _nextDrop;
        private Vector2Int _entry;
        private bool _isWarned, _isSceneCleared, _isPassingAtHost;
        private int _passes, _hurtsBefore;

        public bool IsPassing => _isHost ? _crowd.Count > 0 : _isPassingAtHost;
        public float? HoursToCrowd => !IsPassing && _isWarned ? Mathf.Max(0f, _arrival - _clock.Now) : null;
        public event Action<bool> Passed;

        // Остальным системам нужны все великаны: аномалии бьют и по ним
        public IEnumerable<MadHuman> Humans => _crowd.Concat(_loners);

        public CrowdService(CrowdConfig config, DistrictPlan plan, IUpdateService update, INetworkService network, INoiseService noise, IThreatService threats,
            IResourceManager resources, IConfigsProvider configs, IGridService grid, GiantMap map, DangerClock clock, DangerNews news, CrowdSenses senses, ISharingService sharing) {
            _sharing = sharing;
            _isHost = network.IsHost;
            _config = config;
            _update = update;
            _network = network;
            _noise = noise;
            _threats = threats;
            _resources = resources;
            _configs = configs;
            _grid = grid;
            _map = map;
            _clock = clock;
            _news = news;
            _passing = news.CreateSticky(NotificationType.Alarm);
            _senses = senses;
            _prefab = configs.GetAll<OccurenceConfig>().Where(o => o.Type == OccurenceType.ZombieAttack).SelectMany(o => o.RandomPrefabToSpawn).Select(p => p.GetComponent<AI.Zombie>())
                .FirstOrDefault(z => z != null);
            if (plan == null || _prefab == null) {
                return;
            }

            _startTime = Time.time + StartDelay;
            _sharing.Share(CrowdKey, Write, Read);
            _sharing.Listen(PassedKey, r => Passed?.Invoke(r.ReadBoolean()));
            _update.Register(this);
            if (!_isHost) {
                return;
            }

            _roads = new CrowdRoads(plan, map);
            _arrival = (config.FirstDay - 1) * 24f + PickHour();
            _noise.Made += _senses.Hear;
        }

        private void Write(SharedWriter writer) {
            writer.Write(IsPassing);
            writer.Write(_entry);
            writer.Write(_isWarned);
            writer.Write(_arrival);
        }

        private void Read(SharedReader reader) {
            bool wasPassing = _isPassingAtHost;
            _isPassingAtHost = reader.ReadBoolean();
            _entry = reader.ReadCell();
            _isWarned = reader.ReadBoolean();
            _arrival = reader.ReadSingle();
            if (wasPassing != _isPassingAtHost) {
                ShowPassing(_isPassingAtHost);
            }
        }

        private void ShowPassing(bool isPassing) {
            _passing.Show(isPassing ? Localization.Get("Толпа идёт. Сидите тихо, она пройдёт мимо") : null, "Затаитесь: клавиша X", _entry);
        }

        // Человек, поставленный в сцену ещё для нарисованной карты: в городе они ходят по своим привычкам.
        // Выключенный предмет сеть вторым игрокам не выключает, поэтому каждый прячет его сам
        private static void RemoveDrawnGiants() {
            foreach (AI.Zombie giant in ActiveObjects<AI.Zombie>.All.Where(z => z.NetworkObject.InScenePlaced).ToList()) {
                giant.gameObject.SetActive(false);
            }
        }

        private float PickHour() => Random.Range(_config.ArrivalHours.x, _config.ArrivalHours.y);

        public void Summon() {
            _isWarned = true;
            _arrival = _clock.Now;
        }

        public void Update() {
            if (Time.time < _startTime) {
                return;
            }

            if (!_isSceneCleared) {
                _isSceneCleared = true;
                RemoveDrawnGiants();
            }

            if (!_isHost) {
                return;
            }

            if (_loners.Count == 0 && _clock.Day >= _config.LonersFromDay) {
                AddLoners();
            }

            if (!IsPassing) {
                Await();
            }

            bool wasPassing = IsPassing;
            RemoveGone(_crowd);
            RemoveGone(_loners);
            if (IsPassing) {
                Litter();
            } else if (wasPassing) {
                Finish();
            }
        }

        private void Await() {
            float left = _arrival - _clock.Now;
            // Время перескочило вперёд: толпа давно прошла без нас
            if (!_isWarned && left < 0f) {
                Plan();
                return;
            }

            if (!_isWarned && left <= _config.WarningHours) {
                _isWarned = true;
                _news.Tell("Заберите своих с улицы и занавесьте проёмы. Когда толпа подойдёт, нажмите «Затаиться»", NotificationType.Warning, "Через {0} ч мимо пройдёт толпа великанов. Спрячьтесь, погасите свет и не шумите", Mathf.CeilToInt(left));
            }

            if (left > 0f) {
                return;
            }

            if (!TryStart()) {
                Plan();
            }
        }

        private void Plan() {
            _isWarned = false;
            _arrival = (_clock.Day - 1 + Random.Range(_config.DaysBetween.x, _config.DaysBetween.y + 1)) * 24f + PickHour();
        }

        private bool TryStart() {
            List<AI.Settler> settlers = ActiveObjects<AI.Settler>.All.ToList();
            if (settlers.Count == 0) {
                return false;
            }

            AI.Settler middle = settlers[Random.Range(0, settlers.Count)];
            if (_roads.Pick(new Vector2(middle.transform.position.x, Storeys.GetGroundY(Mathf.RoundToInt(middle.transform.position.y)))) is not { } road) {
                return false;
            }

            _hurtsBefore = _senses.Hurts;
            int size = Random.Range(_config.Size.x, _config.Size.y + 1) + _passes * _config.GrowthPerPass;
            for (int i = 0; i < size; i++) {
                Vector2 side = Random.insideUnitCircle * SideOfRoad;
                Add(_crowd, road[0], new CrowdHabit(_map, road, side, i * DelayBetween * Random.Range(0.8f, 1.2f)));
            }

            _entry = road[0];
            ShowPassing(true);
            return true;
        }

        private void AddLoners() {
            _habitPlaces ??= _roads.FindHabitPlaces();
            if (_habitPlaces.Count < 2) {
                return;
            }

            for (int i = 0; i < _config.Loners; i++) {
                Add(_loners, _habitPlaces[Random.Range(0, _habitPlaces.Count)], new LonerHabit(_habitPlaces));
            }
        }

        private void Add(List<MadHuman> humans, Vector2Int cell, IHabit habit) {
            AI.Zombie body = _network.InstantiateAndSpawn(_prefab, new Vector3(cell.x, cell.y));
            MadHuman human = new(_config, _senses, _map, body, habit);
            humans.Add(human);
            _threats.Add(human);
        }

        // Тела двигает Zombie.Update, здесь только ушедшие
        private void RemoveGone(List<MadHuman> humans) {
            for (int i = humans.Count - 1; i >= 0; i--) {
                MadHuman human = humans[i];
                if (human.IsAlive && !human.IsDone) {
                    continue;
                }

                human.Leave();
                _threats.Remove(human);
                humans.RemoveAt(i);
            }
        }

        private void Litter() {
            if (Time.time >= _nextDrop) {
                _nextDrop = Time.time + DropInterval;
                Drop();
            }
        }

        private void Finish() {
            _passes++;
            ShowPassing(false);
            bool isUnharmed = _senses.Hurts == _hurtsBefore;
            _news.Tell(isUnharmed ? "Можно выходить: на дороге могли остаться вещи" : "Раненых лечат на станции ухода", NotificationType.Info, isUnharmed ? "Толпа прошла мимо и никого не заметила" : "Толпа прошла. Осмотрите раненых");
            Plan();
            Passed?.Invoke(isUnharmed);
            _sharing.Tell(PassedKey, w => w.Write(isUnharmed));
        }

        // Добыча после толпы так себе, но её можно подобрать
        private void Drop() {
            if (Random.value > _config.DropChance) {
                return;
            }

            List<ResourceType> known = _config.Drops.Where(t => _configs.Get<GameResources.ResourcesConfig>().ResourcesPrefabs.Any(p => p.Type == t)).ToList();
            Vector2Int cell = _crowd[Random.Range(0, _crowd.Count)].Cell;
            if (known.Count > 0 && !_grid.IsOccupiedPos(cell.x, cell.y)) {
                _resources.SpawnResource(new Vector3(cell.x, cell.y), known[Random.Range(0, known.Count)], Random.Range(_config.DropAmount.x, _config.DropAmount.y + 1));
            }
        }

        public void Dispose() {
            _noise.Made -= _senses.Hear;
            _update.Unregister(this);
        }
    }
}
