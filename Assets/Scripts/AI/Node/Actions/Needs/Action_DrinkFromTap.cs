using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_DrinkFromTap : BTNode {
        // Из кулера пьют досыта, а тут только чтобы не засохнуть
        private const float SatietyPerSecond = 6f, EnoughShare = 0.6f, ThoughtValue = -4f, ThoughtHours = 12f;

        private readonly Settler _settler;
        private readonly IMoodService _mood;

        public Action_DrinkFromTap(Settler settler) {
            _settler = settler;
            _mood = ServiceLocator.Container.Single<IMoodService>();
        }

        public override BTNodeState Evaluate() {
            HouseTap tap = _settler.Data.targets.Tap;
            Settler_SatietyData satiety = _settler.Data.needs.Value.SatietyData;
            if (tap == null || !tap.HasWater || satiety.Percentage >= EnoughShare) {
                if (satiety.isDrinking) {
                    _settler.StopInteract();
                    _mood.Remember(_settler, "пил из-под крана", ThoughtValue, ThoughtHours);
                }

                satiety.isDrinking = false;
                _settler.Data.targets.Tap = null;
                return _state = satiety.IsCritical ? BTNodeState.Failure : BTNodeState.Success;
            }

            if (!satiety.isDrinking) {
                satiety.isDrinking = true;
                _settler.StartInteract(tap);
            }

            satiety.currentSatiety += SatietyPerSecond * Time.deltaTime;
            return _state = BTNodeState.Running;
        }
    }
}
