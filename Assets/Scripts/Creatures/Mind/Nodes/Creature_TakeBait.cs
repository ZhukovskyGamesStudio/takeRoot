using System.Linq;
using UnityEngine;

namespace Survival {
    public class Creature_TakeBait : CreatureAction {
        private const float SmellInterval = 2f, Reached = 1.6f, Hurry = 1.2f;

        private Bait _bait;
        private float _nextSmell;

        public Creature_TakeBait(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() {
            if (Time.time < _nextSmell || ActiveObjects<Bait>.All.Count == 0 || Mind.Creature.IsAsleep) {
                return false;
            }

            _nextSmell = Time.time + SmellInterval;
            _bait = ActiveObjects<Bait>.All.Where(b => GetDistance(b) < Config.BaitRadius).OrderBy(GetDistance).FirstOrDefault();
            // Приманка в доме или за забором: чует, но не доберётся
            return _bait != null && (GetDistance(_bait) <= Reached || World.Map.IsOutdoors(_bait.Cell) && Mind.GoTo(_bait.Cell, Config.WalkSpeed * Hurry));
        }

        private float GetDistance(Bait bait) => Vector2.Distance(bait.transform.position, Mind.Position);

        protected override void Begin() {
            Mind.Enter(CreatureState.Baited);
        }

        protected override bool Tick() {
            if (_bait == null) {
                return false;
            }

            if (Mind.Creature.State == CreatureState.Baited) {
                if (GetDistance(_bait) > Reached) {
                    return Mind.Walker.IsMoving;
                }

                Mind.Stop();
                Mind.Enter(CreatureState.EatingBait);
                Restart();
            }

            if (World.Clock.ToHours(Elapsed) < Config.BaitHours) {
                return true;
            }

            // Сытнее вдали от логова — незачем и возвращаться
            if (Mind.Home != null && Vector2.Distance(Mind.Home.Bed, Mind.Position) >= Config.Home.FarMealDistance) {
                Mind.Home.Disturb(Config.Home.UnrestOfFarMeal);
            }

            _bait.Eat();
            return false;
        }
    }
}
