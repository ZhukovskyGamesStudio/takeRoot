using System.Collections.Generic;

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

        public void Collect(AI.Settler settler, List<SpeedReason> reasons) {
            foreach (SettlerTrait trait in _traits.Get(settler)) {
                if (Get(settler, trait) is { } reason) {
                    reasons.Add(reason);
                }
            }
        }

        private SpeedReason? Get(AI.Settler settler, SettlerTrait trait) => trait switch {
            SettlerTrait.EarlyBird when _clock.IsBetween(4f, 13f) => new SpeedReason("жаворонок с утра", Fast),
            SettlerTrait.EarlyBird when _clock.IsBetween(18f, 4f) => new SpeedReason("жаворонок к ночи", Slow),
            SettlerTrait.NightOwl when _clock.IsBetween(20f, 4f) => new SpeedReason("сова ночью", Fast),
            SettlerTrait.NightOwl when _clock.IsBetween(5f, 12f) => new SpeedReason("сова утром", Slow),
            SettlerTrait.FearsDark when _climate.GetLight(settler.PosOnGrid) > Bright => new SpeedReason("светло и не страшно", BrightSpeed),
            SettlerTrait.ColdLover when _climate.GetTemperature(settler.PosOnGrid) < 0f => new SpeedReason("бодрит мороз", Fast),
            SettlerTrait.Hoarder when settler.Data.currJob == JobType.Search => new SpeedReason("любит обыскивать", Fast),
            _ => null
        };
    }
}
