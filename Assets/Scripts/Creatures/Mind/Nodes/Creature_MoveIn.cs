using System.Linq;
using UnityEngine;

namespace Survival {
    // Идёт в новое логово и выламывает вход
    public class Creature_MoveIn : CreatureAction {
        private const int DoorReach = 10;

        public Creature_MoveIn(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.Home is { IsOpened: false, IsUnbearable: false };

        protected override void Begin() {
            Mind.Enter(CreatureState.Roaming);
            Vector2Int door = CreatureHomes.GetEntrances(Mind.Home.House).First();
            if (World.Places.FindOutside(door, Mind.Walker.Avoided, DoorReach) is not { } place || !Mind.GoTo(place, Config.WalkSpeed)) {
                // К двери не подойти: пусть ищет другой дом
                Mind.Stop();
                Mind.Home.Disturb(1f);
            }
        }

        protected override bool Tick() {
            if (Mind.Walker.IsMoving) {
                return true;
            }

            if (Mind.Home is { IsUnbearable: false }) {
                World.Doors.BreakAll(CreatureHomes.GetEntrances(Mind.Home.House));
                Mind.Home.IsOpened = true;
            }

            return false;
        }
    }
}
