using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_DrinkOpenWater : BTNode {
        // Пьют столько же, сколько из-под крана: только чтобы не засохнуть
        private const float SatietyPerSecond = 6f, EnoughShare = 0.6f, ThoughtValue = -4f, ThoughtHours = 12f;

        private readonly Settler _settler;
        private readonly IMoodService _mood;
        private readonly IWaterSupplyService _supply;
        private readonly IWeatherService _weather;

        public Action_DrinkOpenWater(Settler settler) {
            _settler = settler;
            _mood = ServiceLocator.Container.Single<IMoodService>();
            _supply = ServiceLocator.Container.Single<IWaterSupplyService>();
            _weather = ServiceLocator.Container.Single<IWeatherService>();
        }

        public override BTNodeState Evaluate() {
            Settler_SatietyData satiety = _settler.Data.needs.Value.SatietyData;
            if (_settler.Data.targets.OpenWater == null || !_supply.HasOpenWater || satiety.Percentage >= EnoughShare) {
                if (satiety.isDrinking) {
                    _settler.StopInteract();
                    _mood.Remember(_settler, _weather.Weather.Value.IsRain() ? "пил дождевую воду" : "ел снег", ThoughtValue, ThoughtHours);
                }

                satiety.isDrinking = false;
                _settler.Data.targets.OpenWater = null;
                return _state = satiety.IsCritical ? BTNodeState.Failure : BTNodeState.Success;
            }

            if (!satiety.isDrinking) {
                satiety.isDrinking = true;
                _settler.WorkerAnimator.PlaySearch();
            }

            satiety.currentSatiety += SatietyPerSecond * Time.deltaTime;
            return _state = BTNodeState.Running;
        }
    }
}
