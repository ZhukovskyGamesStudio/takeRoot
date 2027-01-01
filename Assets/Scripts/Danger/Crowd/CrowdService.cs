using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    public class CrowdService : ICrowdService, IUpdatable {
        private const string CrowdKey = "crowd";
        private const float StartDelay = 2f, DropInterval = 6f, SideOfRoad = 2.5f, Shoulder = 1.5f, DelayBetween = 0.9f;

        private readonly CrowdConfig _config;
        private readonly IUpdateService _update;
        private readonly ICreatureService _creatures;
        private readonly IResourceManager _resources;
        private readonly IConfigsProvider _configs;
        private readonly IGridService _grid;
        private readonly GiantMap _map;
        private readonly GameClock _clock;
        private readonly DangerNews _news;
        private readonly StickyNotification _passing;
        private readonly CrowdRoads _roads;
        private readonly bool _isHost;

        private readonly List<Creature> _crowd = new();
        private readonly float _startTime;
        private float _arrival, _nextDrop;
        private Vector2Int _entry;
        private bool _isWarned, _isPassingAtHost;
        private int _passes;

        public bool IsPassing => _isHost ? _crowd.Count > 0 : _isPassingAtHost;
        public float? HoursToCrowd => !IsPassing && _isWarned ? Mathf.Max(0f, _arrival - _clock.Hours) : null;

        public CrowdService(CrowdConfig config, DistrictPlan plan, IUpdateService update, INetworkService network, ICreatureService creatures, IResourceManager resources, IConfigsProvider configs,
            IGridService grid, GiantMap map, GameClock clock, DangerNews news, ISharingService sharing) {
            _isHost = network.IsHost;
            _config = config;
            _update = update;
            _creatures = creatures;
            _resources = resources;
            _configs = configs;
            _grid = grid;
            _map = map;
            _clock = clock;
            _news = news;
            _passing = news.CreateSticky(NotificationType.Alarm);
            if (plan == null) {
                return;
            }

            _startTime = Time.time + StartDelay;
            sharing.Share(CrowdKey, Write, Read);
            if (_isHost) {
                _roads = new CrowdRoads(plan, map);
                _arrival = (config.FirstDay - 1) * 24f + PickHour();
                _update.Register(this);
            }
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
            _passing.Show(isPassing ? Localization.Get("Толпа рядом") : null, _entry);
        }

        private float PickHour() => Random.Range(_config.ArrivalHours.x, _config.ArrivalHours.y);

        public void Summon() {
            _isWarned = true;
            _arrival = _clock.Hours;
        }

        public void Update() {
            if (Time.time < _startTime) {
                return;
            }

            if (!IsPassing) {
                Await();
                return;
            }

            _crowd.RemoveAll(c => c.Mind.IsGone);
            if (IsPassing) {
                Litter();
            } else {
                Finish();
            }
        }

        private void Await() {
            float left = _arrival - _clock.Hours;
            // Время перескочило вперёд: толпа давно прошла без нас
            if (!_isWarned && left < 0f) {
                Plan();
                return;
            }

            if (!_isWarned && left <= _config.WarningHours) {
                _isWarned = true;
                _news.Tell(NotificationType.Warning, "Толпа через {0} ч", Mathf.CeilToInt(left));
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

            int size = Random.Range(_config.Size.x, _config.Size.y + 1) + _passes * _config.GrowthPerPass;
            Vector2 side = Vector2.zero, ahead = Vector2.zero;
            float delay = 0f;
            for (int i = 0; i < size; i++) {
                (side, ahead) = (PickSide(side, ahead), side);
                _crowd.Add(_creatures.Spawn(CreatureKind.Human, road[0], new CrowdRoad(_map, road, side, delay, _config.WalkSpeed)));
                delay += DelayBetween * Random.Range(0.8f, 1.2f);
            }

            _entry = road[0];
            ShowPassing(true);
            return true;
        }

        // Не за спиной у двоих впереди, иначе слились бы в одного
        private static Vector2 PickSide(Vector2 previous, Vector2 ahead) {
            Vector2 side;
            do {
                side = Random.insideUnitCircle * SideOfRoad;
            } while (Vector2.Distance(side, previous) < Shoulder || Vector2.Distance(side, ahead) < Shoulder);

            return side;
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
            _news.Tell(NotificationType.Info, "Толпа прошла");
            Plan();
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
            _update.Unregister(this);
        }
    }
}
