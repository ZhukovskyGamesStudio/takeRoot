using System.Collections.Generic;
using System.Linq;
using AI.Node.Jobs;
using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI {
    // Решает, пора ли бросить дела ради нужды. Только если нужду есть чем закрыть: иначе поселенец зря бросал бы работу
    public class NeedsWatcher {
        private const float CheckInterval = 1f;
        private const float RetryDelay = 10f;

        private readonly Settler _settler;
        private readonly IComfortService _comfort;
        private readonly IWorkPriorityService _works;
        private float _nextCheckTime;

        private SettlerData Data => _settler.Data;
        private Settler_Needs Needs => Data.needs.Value;

        public NeedsWatcher(Settler settler) {
            _settler = settler;
            _comfort = ServiceLocator.Container.Single<IComfortService>();
            _works = ServiceLocator.Container.Single<IWorkPriorityService>();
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
                // Спящего будит только смертельная жажда
                return (!Needs.Energy.isSleeping || Needs.SatietyData.IsCritical) && !IsGoingToEat() && CanEat();
            }

            if (HasDirectOrder() || IsCarrying() && !Needs.SatietyData.IsCritical && !Needs.Energy.IsCriticalTired) {
                return false;
            }

            return CanEat() || Needs.Energy.IsCriticalTired || CanGoToBed() || CanGetCare() || IsAwaitedForCare();
        }

        // Брошенную на полпути ношу подбирают заново, и одна батарея строилась трое суток. Сначала донесёт
        private bool IsCarrying() {
            return Data.buildingTransport.HasResourceInHands || Data.storageTransport.isInHands || Data.refuel.IsInHands;
        }

        // Короткий приказ игрока поселенец доводит до конца. Стройка и исследования могут длиться сколько угодно
        public bool HasDirectOrder() {
            return Data.tactical.IsTactical && (Data.tactical.HasTacticalMovePos || Data.tactical.Target || Data.HasJob);
        }

        private bool IsGoingToEat() {
            return Data.targets.Cooler || Data.targets.Tap || Data.targets.OpenWater != null || Data.targets.ElectricitySource.Exists();
        }

        // Умирает от жажды или без заряда, а до воды или розетки дойти можно
        public bool IsParched() => Needs.SatietyData.IsCritical && CanEat();

        private bool CanEat() {
            if (!Needs.SatietyData.LowSatiety) {
                return false;
            }

            return _settler.Race == Race.Plants
                ? Action_TryFindCoolerWithWater.TryFind(_settler, out _, out _) || Action_TryFindTap.TryFind(_settler, out _, out _) || Action_TryFindOpenWater.TryFind(_settler, out _)
                : Action_TryFindElectricitySource.TryFind(_settler, out _, out _);
        }

        private bool CanGoToBed() {
            return _comfort.IsBedtime(_settler) || _comfort.WantsToSleep(_settler) && _comfort.FindBed(_settler) != null;
        }

        private bool CanGetCare() {
            return Needs.WantsCare && Find<CareStation>().Any(s => s.IsFree && _settler.Mover.HasPath(s.NearPos.position));
        }

        private bool IsAwaitedForCare() {
            return _works.Get(_settler, WorkType.Care) > 0 && Find<CareStation>().Any(s => s.CareSettlerReady && !s.IsFree && s.IsFreeCaregiver && s.SettlerRace != _settler.Race &&
                                                _settler.Mover.HasPath(s.CaregiverPos.position));
        }

        private static IReadOnlyList<T> Find<T>() where T : Object {
            return ActiveObjects<T>.All;
        }
    }
}
