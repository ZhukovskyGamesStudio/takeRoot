using UnityEngine;

namespace Survival {
    // Уходит с карты насовсем
    public class Creature_Leave : CreatureAction {
        private const float Hurry = 1.3f;

        public Creature_Leave(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.IsLeaving;

        protected override void Begin() {
            Mind.Prey = null;
            Vector2Int exit = World.Places.PickExit(Mind.Cell, Mind.Walker.Avoided);
            if (Config.IsFlying) {
                Mind.Enter(CreatureState.Flying);
                Mind.Fly(exit, Config.RunSpeed);
            } else {
                Mind.Enter(CreatureState.Leaving);
                Mind.GoTo(exit, Config.WalkSpeed * Hurry);
            }
        }

        // Дошёл до края карты или дороги к нему нет
        protected override bool Tick() {
            Mind.IsGone = !Mind.Walker.IsMoving;
            return !Mind.IsGone;
        }
    }
}
