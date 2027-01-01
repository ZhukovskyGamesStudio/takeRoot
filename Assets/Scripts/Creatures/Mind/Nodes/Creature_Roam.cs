using UnityEngine;

namespace Survival {
    // Бродит от места к месту, там ест или отдыхает
    public class Creature_Roam : CreatureAction {
        private const int PathLimit = 20000;
        private const float FarmChance = 0.5f;

        private float _rest;

        public Creature_Roam(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => true;

        protected override void Begin() {
            Mind.Enter(CreatureState.Roaming);
            if (Pick() is not { } place || !Mind.GoTo(place, Config.WalkSpeed, false, World.Map.IsEdge(Mind.Cell) ? int.MaxValue : PathLimit)) {
                Stay();
            }
        }

        private Vector2Int? Pick() {
            if (Mind != Mind.Flock.Leader) {
                return Mind.Flock.PickPlace(World.Places, Mind.Flock.Leader.Position, Mind);
            }

            float shy = World.Clock.Day <= Config.ShyDays ? Config.ShyDistance : 0f;
            if (Mind.IsHungry) {
                return PickFarm(shy) ?? World.Places.PickAround(Mind.Flock.Anchor, Config.HungryRoamRadius, Mind.Walker.Avoided, shy);
            }

            return World.Places.PickHabit(Config.Places, Mind.Flock.Anchor, Config.RoamRadius, Mind.Position) ?? World.Places.PickAround(Mind.Flock.Anchor, Config.RoamRadius, Mind.Walker.Avoided, shy);
        }

        private Vector2Int? PickFarm(float shy) {
            if (shy > 0f || Random.value > FarmChance || ActiveObjects<FarmingPlot>.All is not { Count: > 0 } plots) {
                return null;
            }

            return World.Places.FindOutside(Vector2Int.RoundToInt(plots[Random.Range(0, plots.Count)].transform.position), Mind.Walker.Avoided);
        }

        protected override bool Tick() {
            if (Mind.Creature.State != CreatureState.Roaming) {
                return Elapsed < _rest;
            }

            if (!Mind.Walker.IsMoving) {
                Stay();
            }

            return true;
        }

        private void Stay() {
            Mind.Stop();
            Mind.Enter(Random.value < Config.EatChance ? CreatureState.Eating : CreatureState.Resting);
            _rest = Random.Range(Config.RestSeconds.x, Config.RestSeconds.y);
            Restart();
        }
    }
}
