using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Все существа города: появление, обновление и уход. Живут у хоста, второй игрок повторяет присланное
    public class CreatureService : ICreatureService, IUpdatable {
        private const float SlowInterval = 1f;

        private readonly Dictionary<CreatureKind, CreatureConfig> _configs;
        private readonly CreatureWorld _world;
        private readonly IUpdateService _update;
        private readonly INoiseService _noise;
        private readonly IThreatService _threats;
        private readonly CreaturePopulation _population;
        private readonly bool _isHost;
        private readonly List<Creature> _creatures = new();
        private int _lastNumber;
        private float _nextSlow;

        public IReadOnlyList<Creature> Creatures => _creatures;
        public IEnumerable<Room> Lairs => _creatures.Where(c => c.Mind?.Home != null).Select(c => c.Mind.Home.Room);

        public CreatureService(IReadOnlyList<CreatureConfig> configs, CreatureWorld world, IUpdateService update, INetworkService network, INoiseService noise, IThreatService threats) {
            _configs = configs.ToDictionary(c => c.Kind);
            _world = world;
            _update = update;
            _noise = noise;
            _threats = threats;
            _isHost = network.IsHost;
            CreatureSharing.Share(world.Sharing, this);
            if (_isHost) {
                _population = new CreaturePopulation(configs, world, this);
                _noise.Made += OnNoise;
            }

            _update.Register(this);
        }

        public Creature Spawn(CreatureKind kind, Vector2Int cell, CrowdRoad road = null) => Spawn(new Flock(_configs[kind], cell), cell, road);

        public Creature Spawn(Flock flock, Vector2Int cell, CrowdRoad road = null) {
            Creature creature = new(++_lastNumber, flock.Config, cell);
            creature.Mind = new CreatureMind(creature, _world, flock) { Road = road };
            _creatures.Add(creature);
            if (creature.Config.Attack.IsFirst || creature.Config.Attack.FightsBack) {
                _threats.Add(creature);
            }

            return creature;
        }

        public void Update() {
            if (!_isHost) {
                foreach (Creature creature in _creatures) {
                    creature.Echo.Update();
                }

                return;
            }

            _population.Update();
            for (int i = _creatures.Count - 1; i >= 0; i--) {
                _creatures[i].Mind.Update();
                if (_creatures[i].Mind.IsGone) {
                    Remove(_creatures[i]);
                }
            }

            if (Time.time >= _nextSlow) {
                _nextSlow = Time.time + SlowInterval;
                float hours = _world.Clock.ToHours(SlowInterval);
                foreach (Creature creature in _creatures) {
                    creature.Mind.UpdateSlow(hours);
                }
            }
        }

        private void Remove(Creature creature) {
            _creatures.Remove(creature);
            _threats.Remove(creature);
            creature.Mind?.Flock.Remove(creature.Mind);
            creature.Remove();
        }

        private void OnNoise(Noise noise) {
            foreach (Creature creature in _creatures) {
                creature.Mind.Hear(noise);
            }
        }

        public Creature Find(int number) => _creatures.Find(c => c.Number == number);

        public Creature GetOrCreate(int number, CreatureKind kind) {
            Creature creature = Find(number);
            if (creature == null) {
                creature = new Creature(number, _configs[kind], Vector2.zero);
                creature.Echo = new CreatureEcho(creature);
                _creatures.Add(creature);
            }

            return creature;
        }

        public void KeepOnly(HashSet<int> alive) {
            foreach (Creature gone in _creatures.Where(c => !alive.Contains(c.Number)).ToList()) {
                Remove(gone);
            }
        }

        public void Dispose() {
            _noise.Made -= OnNoise;
            _update.Unregister(this);
        }
    }
}
