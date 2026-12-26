using System.Linq;
using UnityEngine;

namespace AI {
    // Решает, пора ли бросить дела ради нужды. Только если нужду есть чем закрыть: иначе поселенец зря бросал бы работу
    public class NeedsWatcher {
        private const float CheckInterval = 1f;
        private const float RetryDelay = 10f;

        private readonly Settler _settler;
        private float _nextCheckTime;

        private SettlerData Data => _settler.Data;
        private Settler_Needs Needs => Data.needs.Value;

        public NeedsWatcher(Settler settler) {
            _settler = settler;
        }

        // Нужду закрыть не вышло: не дёргаем поселенца от работы каждую секунду
        public void Postpone() {
            _nextCheckTime = Time.time + RetryDelay;
        }

        public bool ShouldServe(bool isAlreadyServing) {
            if (Time.time < _nextCheckTime) {
                return false;
            }

            _nextCheckTime = Time.time + CheckInterval;
            if (isAlreadyServing) {
                return !Needs.Energy.isSleeping && !IsGoingToEat() && CanEat();
            }

            if (HasDirectOrder()) {
                return false;
            }

            return CanEat() || Needs.Energy.IsCriticalTired || CanGoToBed() || CanGetCare() || IsAwaitedForCare();
        }

        // Короткий приказ игрока поселенец доводит до конца. Стройка и исследования могут длиться сколько угодно
        private bool HasDirectOrder() {
            return Data.tactical.IsTactical && (Data.tactical.HasTacticalMovePos || Data.tactical.Target || Data.HasJob);
        }

        private bool IsGoingToEat() {
            return Data.targets.Cooler || Data.targets.ElectricitySource;
        }

        private bool CanEat() {
            if (!Needs.SatietyData.LowSatiety) {
                return false;
            }

            return _settler.Race == Race.Plants
                ? Action_TryFindCoolerWithWater.TryFind(_settler, out _, out _)
                : Action_TryFindElectricitySource.TryFind(_settler, out _, out _);
        }

        private bool CanGoToBed() {
            return Needs.Energy.IsTired && Find<Bed>().Any(b => (b.IsFree || b == Data.targets.Bed) && b.Race == _settler.Race && _settler.Mover.HasPath(b.NearPos.position));
        }

        private bool CanGetCare() {
            return Needs.CareData.LowCare && Find<CareStation>().Any(s => s.IsFree && _settler.Mover.HasPath(s.NearPos.position));
        }

        private bool IsAwaitedForCare() {
            return Find<CareStation>().Any(s => s.CareSettlerReady && !s.IsFree && s.IsFreeCaregiver && s.SettlerRace != _settler.Race &&
                                                _settler.Mover.HasPath(s.CaregiverPos.position));
        }

        private static T[] Find<T>() where T : Object {
            return Object.FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }
    }
}
