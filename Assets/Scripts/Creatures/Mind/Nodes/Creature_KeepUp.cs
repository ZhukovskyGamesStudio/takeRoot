using UnityEngine;

namespace Survival {
    // Отстал от вожака — догоняет
    public class Creature_KeepUp : CreatureAction {
        private const int PathLimit = 3000;
        private const float Behind = 2f, Hurry = 1.15f, RetrySeconds = 2f;

        private float _nextTry;

        public Creature_KeepUp(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() {
            CreatureMind leader = Mind.Flock.Leader;
            if (leader == Mind || Time.time < _nextTry || leader.Creature.IsInAir || Vector2.Distance(leader.Position, Mind.Position) < Config.FlockSpread * Behind) {
                return false;
            }

            _nextTry = Time.time + RetrySeconds;
            return World.Places.PickAround(leader.Position, Config.FlockSpread, Mind.Walker.Avoided) is { } place && Mind.GoTo(place, Config.WalkSpeed * Hurry, false, PathLimit);
        }

        protected override void Begin() {
            Mind.Enter(CreatureState.Following);
        }

        protected override bool Tick() => Mind.Walker.IsMoving;
    }
}
