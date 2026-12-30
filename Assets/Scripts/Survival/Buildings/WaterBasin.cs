using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Таз с водой: чем теплее в комнате, тем больше испаряется. У батареи и печки работает лучше всего, в мороз замерзает
    public class WaterBasin : Appliance {
        private const float FreezingPoint = 2f, FullPowerAt = 24f, MaxPower = 1.4f;

        private IClimateService _climate;

        protected override string WorkingKey => "увлажняет";
        protected override string IdleKey => "замёрзла";
        public override string NameKey => "вода в тазу";

        private float Temperature => (_climate ??= ServiceLocator.Container.Single<IClimateService>()).GetTemperature(Cell);

        public override float Moisture => base.Moisture * Mathf.Clamp(Mathf.InverseLerp(FreezingPoint, FullPowerAt, Temperature), 0.1f, 1f) * MaxPower;

        protected override bool CanWork => Temperature > FreezingPoint;
    }
}
