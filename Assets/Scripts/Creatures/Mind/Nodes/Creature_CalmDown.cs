using UnityEngine;

namespace Survival {
    // Отстал, но ещё смотрит в ту сторону, куда убежала добыча
    public class Creature_CalmDown : CreatureAction {
        public Creature_CalmDown(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Time.time < Mind.CalmUntil;

        protected override void Begin() {
            Mind.Enter(CreatureState.Calming);
            Mind.Stop();
        }

        protected override bool Tick() => Time.time < Mind.CalmUntil;
    }
}
