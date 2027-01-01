using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Спит в своём логове, в тепле или где застала ночь. Домой идёт уже сонный: дойдёт — уляжется
    public class Creature_Sleep : CreatureAction {
        private const float Reached = 1.6f, ReachedAmongOwn = 0.5f, WarmthRadius = 35f, SafeDistance = 3f;
        private const int WarmPlaces = 8, PathLimit = 6000;

        private bool _isNap;
        private Vector2Int? _bed;

        public Creature_Sleep(CreatureMind mind) : base(mind) { }

        private bool IsNight {
            get {
                float hour = World.Clock.Hour, wake = Config.WakeHour, sleep = Config.SleepHour;
                return wake < sleep ? hour >= sleep || hour < wake : hour >= sleep && hour < wake;
            }
        }

        private bool IsHibernating => Config.IsHibernating && Mind.IsWinter;

        protected override bool CanStart() => IsNight || IsHibernating || Config.NapEvery > 0f && Time.time >= Mind.NextNap;

        protected override void Begin() {
            _isNap = !IsNight && !IsHibernating;
            Mind.Enter(CreatureState.GoingToSleep);
            Mind.Stop();
            _bed = Mind.Home?.Bed ?? (Mind.Flock.Leader != Mind ? Mind.Flock.PickPlace(World.Places, Mind.Flock.Leader.Position, Mind) : Config.IsWarmthLover ? FindWarmPlace() : null);
        }

        // Печка в открытом доме лучше двора, а у людей под боком не уснёшь
        private Vector2Int? FindWarmPlace() {
            List<Vector2Int> places = new();
            foreach (IClimateSource source in ActiveObjects<IClimateSource>.All) {
                if (source.Heat > 0f && World.Map.IsReachable(source.Cell + Vector2Int.down)) {
                    places.Add(source.Cell + Vector2Int.down);
                }
            }

            for (int i = 0; i < WarmPlaces; i++) {
                if (World.Places.PickHabit(Config.Places, Mind.Position, WarmthRadius, Mind.Position, 0f) is { } habit) {
                    places.Add(habit);
                }
            }

            Vector2Int? best = null;
            float bestWarmth = float.MinValue;
            foreach (Vector2Int place in places) {
                // Одинаково тёплые выбирает наугад
                float warmth = World.Climate.GetTemperature(place) + World.Climate.GetLight(place) * 5f + Random.value;
                if (warmth > bestWarmth && Vector2.Distance(place, Mind.Position) < WarmthRadius && World.Senses.FindVisible(place, Config, Config.FearRadius + SafeDistance) == null) {
                    best = place;
                    bestWarmth = warmth;
                }
            }

            return best;
        }

        protected override bool Tick() {
            if (!Mind.Creature.IsAsleep) {
                if (_bed is { } bed && Vector2.Distance(Mind.Position, bed) > (Mind.Flock.Leader == Mind ? Reached : ReachedAmongOwn)) {
                    if (Mind.Walker.IsMoving || Mind.GoTo(bed, Config.WalkSpeed, false, Mind.Home == null ? PathLimit : int.MaxValue)) {
                        return true;
                    }

                    // К своему логову не пройти: переночует здесь и поищет другое
                    Mind.Home?.Disturb(1f);
                }

                Mind.Stop();
                Mind.Enter(IsHibernating ? CreatureState.Hibernating : CreatureState.Sleeping);
                Restart();
            }

            return _isNap ? World.Clock.ToHours(Elapsed) < Config.NapHours : IsNight || IsHibernating;
        }

        protected override void End() {
            if (_isNap) {
                Mind.NextNap = Time.time + Config.NapEvery / World.Clock.ToHours(1f);
            }
        }
    }
}
