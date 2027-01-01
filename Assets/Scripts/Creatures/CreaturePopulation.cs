using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Кто живёт в городе. Первых расставляет по сиду города, потом новые приходят с края карты
    public class CreaturePopulation {
        // Сцена и сеть поднимаются не сразу
        private const float StartDelay = 1.5f, CheckInterval = 2f;
        private const float StartDistance = 20f;
        private const int Tries = 30, Everywhere = 10000;

        private readonly CreatureWorld _world;
        private readonly CreatureService _creatures;
        private readonly List<CreatureConfig> _configs;
        private readonly Dictionary<CreatureConfig, List<Flock>> _flocks = new();
        private readonly Dictionary<CreatureConfig, float> _arrivals = new();

        // Отсюда уже уходили
        private readonly List<PlacedHouse> _abandoned = new();
        private float _nextCheck;

        public CreaturePopulation(IReadOnlyList<CreatureConfig> configs, CreatureWorld world, CreatureService creatures) {
            _world = world;
            _creatures = creatures;
            _configs = configs.Where(c => c.Flocks.y > 0).ToList();
            _nextCheck = Time.time + StartDelay;
        }

        public void Update() {
            if (Time.time < _nextCheck) {
                return;
            }

            _nextCheck = Time.time + CheckInterval;
            foreach (CreatureConfig config in _configs.Where(c => _world.Clock.Day >= c.FromDay)) {
                if (!_flocks.TryGetValue(config, out List<Flock> flocks)) {
                    _flocks[config] = flocks = new List<Flock>();
                    Settle(config, flocks);
                }

                flocks.RemoveAll(f => f.Members.Count == 0);
                Replenish(config, flocks);
                foreach (Flock flock in flocks.Where(f => f.Leader.Home is { IsUnbearable: true } && !f.Leader.IsLeaving)) {
                    MoveHome(flock.Leader);
                }
            }
        }

        private void Settle(CreatureConfig config, List<Flock> flocks) {
            Random.State state = Random.state;
            Random.InitState(unchecked(LevelSelection.CitySeed * 397 ^ LevelSelection.Cell.GetHashCode() * 31 ^ (int)config.Kind));
            int count = Random.Range(config.Flocks.x, config.Flocks.y + 1);
            for (int i = 0; i < count; i++) {
                if (config.Home.IsInHouse) {
                    SettleAtHome(config, flocks);
                } else if (PickPlace(config) is { } place) {
                    flocks.Add(Spawn(config, place, place));
                }
            }

            Random.state = state;
        }

        private void SettleAtHome(CreatureConfig config, List<Flock> flocks) {
            if (FindHome() is not { } home) {
                return;
            }

            // Вход выломан ещё до поселенцев
            _world.Doors.BreakAll(CreatureHomes.GetEntrances(home.House));
            home.IsOpened = true;
            Flock flock = Spawn(config, home.Bed, home.Bed);
            SetHome(flock.Leader, home);
            flocks.Add(flock);
        }

        private Flock Spawn(CreatureConfig config, Vector2Int cell, Vector2 anchor) {
            Flock flock = new(config, anchor);
            int size = Random.Range(config.FlockSize.x, config.FlockSize.y + 1);
            for (int i = 0; i < size; i++) {
                _creatures.Spawn(flock, i == 0 ? cell : flock.PickPlace(_world.Places, cell, null, _world.Map.IsEdge(cell)) ?? cell);
            }

            return flock;
        }

        // Своё место стаи: не под носом у поселения
        private Vector2Int? PickPlace(CreatureConfig config) {
            float distance = Mathf.Max(StartDistance, config.ShyDays > 0 ? config.ShyDistance : 0f);
            for (int i = 0; i < Tries; i++) {
                Vector2Int? place = _world.Places.PickHabit(config.Places, _world.Places.Settlement, Everywhere, _world.Places.Settlement, distance);
                place ??= _world.Places.PickAround(_world.Map.Area.center, _world.Map.Area.width / 2f, null, distance);
                if (place != null && _creatures.Creatures.All(c => c.Config != config || Vector2.Distance(c.Position, place.Value) > StartDistance)) {
                    return place;
                }
            }

            return null;
        }

        private void Replenish(CreatureConfig config, List<Flock> flocks) {
            if (flocks.Count >= config.Flocks.y) {
                _arrivals.Remove(config);
                return;
            }

            if (!_arrivals.TryGetValue(config, out float arrival)) {
                _arrivals[config] = _world.Clock.Hours + Random.Range(config.ArrivalHours.x, config.ArrivalHours.y);
            } else if (_world.Clock.Hours >= arrival) {
                _arrivals.Remove(config);
                Arrive(config, flocks);
            }
        }

        private void Arrive(CreatureConfig config, List<Flock> flocks) {
            CreatureHome home = config.Home.IsInHouse ? FindHome() : null;
            if (config.Home.IsInHouse && home == null || _world.Places.PickEntry() is not { } entry || PickPlace(config) is not { } place) {
                return;
            }

            Flock flock = Spawn(config, entry, place);
            flocks.Add(flock);
            if (home != null) {
                SetHome(flock.Leader, home);
            }
        }

        private CreatureHome FindHome() {
            List<PlacedHouse> taken = _abandoned.Concat(_creatures.Lairs.Select(r => r.House)).ToList();
            return _world.Homes.Pick(taken) is { } room ? new CreatureHome(room, _world.Homes.FindBed(room)) : null;
        }

        private void SetHome(CreatureMind mind, CreatureHome home) {
            mind.Settle(home);
            PathHazards.Set(mind, _world.Homes.GetSurroundings(home.House));
        }

        // Здесь житья не дают. Другого дома нет — уходит из города
        private void MoveHome(CreatureMind mind) {
            _abandoned.Add(mind.Home.House);
            PathHazards.Remove(mind);
            if (FindHome() is { } home) {
                SetHome(mind, home);
            } else {
                mind.Abandon();
            }
        }
    }
}
