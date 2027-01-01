namespace Survival {
    // Насторожился: стоит и смотрит на проходящего
    public class Creature_Watch : CreatureAction {
        public Creature_Watch(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.Watched != null;

        protected override void Begin() {
            Mind.Enter(CreatureState.Alert);
            Mind.Stop();
            Mind.Walker.LookAt(Mind.Watched!.Value);
            Mind.Watched = null;
        }

        protected override bool Tick() => Elapsed < Config.AlertSeconds;
    }
}
