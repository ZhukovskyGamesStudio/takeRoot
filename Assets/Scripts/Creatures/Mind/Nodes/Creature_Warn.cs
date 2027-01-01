using UnityEngine;

namespace Survival {
    // Заметив, сначала принюхивается, потом рычит, и только потом гонится. Без предупреждения кидается сразу
    public class Creature_Warn : CreatureAction {
        private bool _isRoaring;

        public Creature_Warn(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.Suspect != null;

        protected override void Begin() {
            _isRoaring = false;
            Mind.Lure = null;
            if (Config.Attack.SniffSeconds > 0f) {
                Mind.Enter(CreatureState.Alert);
                Face(Mind.Suspect);
            }
        }

        private void Face(AI.Settler settler) {
            Mind.Stop();
            Mind.Walker.LookAt(settler.transform.position);
        }

        protected override bool Tick() {
            if (!_isRoaring && (Elapsed < Config.Attack.SniffSeconds || TryRoar())) {
                return true;
            }

            if (!_isRoaring || Elapsed < Config.Attack.RoarSeconds) {
                return _isRoaring;
            }

            if (Find(Config.Attack.ChaseRadius) is { } settler) {
                Mind.Prey = settler;
            } else {
                // Послушались и отошли
                Mind.GiveUp(Config.IgnoreSeconds / 4f);
            }

            return false;
        }

        private bool TryRoar() {
            if (Find(float.MaxValue) is not { } settler) {
                return false;
            }

            _isRoaring = true;
            Restart();
            if (Config.Attack.RoarSeconds > 0f) {
                Mind.Enter(CreatureState.Warning);
                Face(settler);
                World.News.TellAt(Mind.Position, NotificationType.Alarm, "{0} рычит", Localization.Get(Config.Name));
            }

            return true;
        }

        private AI.Settler Find(float radius) => World.Senses.FindVisible(Mind.Cell, Config, radius);

        protected override void End() {
            Mind.Suspect = null;
        }
    }
}
