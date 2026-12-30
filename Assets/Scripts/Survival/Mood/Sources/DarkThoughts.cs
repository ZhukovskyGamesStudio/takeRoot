using System.Collections.Generic;

namespace Survival {
    // Темнота страшна только тем, кто её боится
    public class DarkThoughts : IThoughtSource {
        public const float Dark = 0.08f;

        private readonly IClimateService _climate;
        private readonly ITraitService _traits;

        public DarkThoughts(IClimateService climate, ITraitService traits) {
            _climate = climate;
            _traits = traits;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            if (_traits.Has(settler, SettlerTrait.FearsDark) && !settler.Data.needs.Value.Energy.isSleeping && _climate.GetLight(settler.PosOnGrid) < Dark) {
                thoughts.Add(new Thought("страшно в темноте", -9f, "Поставьте лампу или поселите у окна."));
            }
        }
    }
}
