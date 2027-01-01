using System.Linq;

namespace Survival {
    // Провалился. Вырвется сам, но жить рядом с ловушками не останется
    public class Creature_Trapped : CreatureAction {
        private Trap _trap;

        public Creature_Trapped(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => !Mind.IsLeaving && (_trap = Trap.FindSet(Mind.Cell)) != null;

        protected override void Begin() {
            Mind.Enter(CreatureState.Trapped);
            Mind.Stop();
            Mind.Prey = null;
            _trap.Spring();
            Mind.Walker.Step(_trap.Middle, float.MaxValue);
            foreach (Bait bait in ActiveObjects<Bait>.All.Where(b => _trap.Contains(b.Cell)).ToList()) {
                bait.Eat();
            }

            World.News.TellAt(Mind.Position, NotificationType.Info, "{0} в ловушке", Localization.Get(Config.Name));
        }

        protected override bool Tick() => World.Clock.ToHours(Elapsed) < Config.TrapHours;

        protected override void End() {
            if (_trap != null) {
                _trap.Break();
            }

            Mind.GiveUp(Config.IgnoreSeconds);
            Mind.Home?.Disturb(1f);
        }
    }
}
