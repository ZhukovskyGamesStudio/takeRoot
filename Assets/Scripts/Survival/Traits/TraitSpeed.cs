namespace Survival {
    // Как характер меняет скорость: по часам, на свету и на морозе
    public class TraitSpeed {
        private const float Fast = 1.2f, Slow = 0.85f, Bright = 0.35f, BrightSpeed = 1.12f;

        private readonly ITraitService _traits;
        private readonly SurvivalClock _clock;
        private readonly IClimateService _climate;

        public TraitSpeed(ITraitService traits, SurvivalClock clock, IClimateService climate) {
            _traits = traits;
            _clock = clock;
            _climate = climate;
        }

        public float Get(AI.Settler settler) {
            float speed = 1f;
            foreach (SettlerTrait trait in _traits.Get(settler)) {
                speed *= trait switch {
                    SettlerTrait.EarlyBird => _clock.IsBetween(4f, 13f) ? Fast : _clock.IsBetween(18f, 4f) ? Slow : 1f,
                    SettlerTrait.NightOwl => _clock.IsBetween(20f, 4f) ? Fast : _clock.IsBetween(5f, 12f) ? Slow : 1f,
                    SettlerTrait.FearsDark => _climate.GetLight(settler.PosOnGrid) > Bright ? BrightSpeed : 1f,
                    SettlerTrait.ColdLover => _climate.GetTemperature(settler.PosOnGrid) < 0f ? Fast : 1f,
                    SettlerTrait.Hoarder => settler.Data.currJob == JobType.Search ? Fast : 1f,
                    _ => 1f
                };
            }

            return speed;
        }
    }
}
