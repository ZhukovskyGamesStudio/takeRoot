using UnityEngine;

namespace Survival {
    // Идёт на шум или на свет и осматривается. У чужого окна может постучать, а хлипкую дверь и вынести
    public class Creature_Investigate : CreatureAction {
        private const int PathLimit = 6000;
        private const float Hurry = 1.2f, NearDoor = 3.5f;

        public Creature_Investigate(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() {
            if (Mind.Lure is not { } lure) {
                return false;
            }

            Mind.Lure = null;
            return Mind.GoTo(lure, Config.WalkSpeed * Hurry, false, PathLimit);
        }

        protected override void Begin() {
            Mind.Enter(CreatureState.Investigating);
        }

        protected override bool Tick() {
            if (Mind.Creature.State == CreatureState.Investigating) {
                if (Mind.Walker.IsMoving) {
                    return true;
                }

                Mind.Enter(CreatureState.Lingering);
                Restart();
            }

            if (Elapsed < Config.LingerSeconds) {
                return true;
            }

            if (Config.IsKnocking) {
                Knock();
            }

            Mind.Ignore(Config.IgnoreSeconds);
            return false;
        }

        private void Knock() {
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (Vector2.Distance(settler.PosOnGrid, Mind.Position) < NearDoor * 2f) {
                    World.Mood.Remember(settler, "кто-то стучал в дверь", -4f, 8f);
                }
            }

            if (Random.value < Config.DoorBreakChance && World.Doors.TryBreak(Mind.Position, NearDoor)) {
                World.News.TellAt(Mind.Position, NotificationType.Warning, "Дверь выломана");
            }
        }
    }
}
