using UnityEngine;

namespace Survival {
    // Прочь от того, кто напугал. Птицы перелетают напрямик
    public class Creature_Flee : CreatureAction {
        private const int Tries = 8, PathLimit = 3000;
        private const float Spread = 50f, Variety = 4f, LandingFrom = 3.5f;

        public Creature_Flee(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.Danger != null;

        protected override void Begin() {
            Vector2 danger = Mind.Danger!.Value;
            Mind.Danger = null;
            Mind.Lure = null;
            Mind.Stop();
            if (Config.IsFlying) {
                FlyAway(danger);
            } else {
                RunAway(danger);
            }
        }

        private void RunAway(Vector2 danger) {
            Mind.Enter(CreatureState.Fleeing);
            for (int i = 0; i < Tries; i++) {
                Vector2 middle = Mind.Position + GetAway(danger, i) * Random.Range(Config.FleeDistance.x, Config.FleeDistance.y);
                if (World.Places.PickAround(middle, Variety, Mind.Walker.Avoided) is { } place && Mind.GoTo(place, Config.RunSpeed, false, PathLimit)) {
                    return;
                }
            }
        }

        // Место выбирает вожак, остальные садятся рядом
        private void FlyAway(Vector2 danger) {
            Mind.Enter(CreatureState.Flying);
            if (Mind == Mind.Flock.Leader || Vector2.Distance(Mind.Flock.Anchor, danger) < Config.FleeDistance.x) {
                Mind.Flock.Anchor = PickLanding(danger);
            }

            Vector2Int place = World.Places.PickAround(Mind.Flock.Anchor, Config.FlockSpread, null) ?? Vector2Int.RoundToInt(Mind.Flock.Anchor);
            Mind.Fly(place, Config.RunSpeed * Random.Range(0.85f, 1.1f));
        }

        private Vector2 PickLanding(Vector2 danger) {
            for (int i = 0; i < Tries; i++) {
                Vector2 middle = Mind.Position + GetAway(danger, i) * Random.Range(Config.FleeDistance.x, Config.FleeDistance.y);
                if ((World.Places.PickHabit(Config.Places, middle, Config.FleeDistance.x, danger, Config.FleeDistance.x) ?? World.Places.PickAround(middle, Variety, null)) is { } place) {
                    return place;
                }
            }

            return Mind.Position;
        }

        // Чем дольше не находится, тем шире оглядывается
        private Vector2 GetAway(Vector2 danger, int attempt) {
            Vector2 away = (Mind.Position - danger).normalized;
            return Quaternion.Euler(0f, 0f, Random.Range(-Spread, Spread) * (1f + attempt / 2f)) * (away == Vector2.zero ? Vector2.right : away);
        }

        protected override bool Tick() {
            if (Mind.Creature.State == CreatureState.Flying && Mind.Walker.DistanceLeft < LandingFrom) {
                Mind.Enter(CreatureState.Landing);
            }

            return Mind.Walker.IsMoving;
        }

        // Отбежав, сразу спать не ложится
        protected override void End() {
            Mind.NextNap = Mathf.Max(Mind.NextNap, Time.time + Config.AlertSeconds * 5f);
        }
    }
}
