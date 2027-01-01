using UnityEngine;

namespace Survival {
    public class Creature_Stunned : CreatureAction {
        public Creature_Stunned(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Time.time < Mind.StunnedUntil;

        protected override void Begin() {
            Mind.Enter(CreatureState.Stunned);
            Mind.Stop();
        }

        protected override bool Tick() => Time.time < Mind.StunnedUntil;

        protected override void End() {
            Mind.GiveUp(0f);
        }
    }
}
