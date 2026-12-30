using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Характер достаётся поселенцу при первом вопросе о нём и больше не меняется
    public class TraitService : ITraitService {
        private const float SecondTraitChance = 0.45f;

        private readonly Dictionary<AI.Settler, List<SettlerTrait>> _traits = new();

        public IReadOnlyList<SettlerTrait> Get(AI.Settler settler) {
            if (!_traits.TryGetValue(settler, out List<SettlerTrait> traits)) {
                _traits[settler] = traits = Roll(settler);
                Apply(settler, traits);
            }

            return traits;
        }

        public bool Has(AI.Settler settler, SettlerTrait trait) {
            IReadOnlyList<SettlerTrait> traits = Get(settler);
            for (int i = 0; i < traits.Count; i++) {
                if (traits[i] == trait) {
                    return true;
                }
            }

            return false;
        }

        public void Set(AI.Settler settler, IEnumerable<SettlerTrait> traits) {
            _traits[settler] = traits.ToList();
            Apply(settler, _traits[settler]);
        }

        private static void Apply(AI.Settler settler, List<SettlerTrait> traits) {
            if (traits.Contains(SettlerTrait.Humming)) {
                ActiveObjects<IClimateSource>.Add(new HummingHeat(settler));
            }
        }

        public string GetName(SettlerTrait trait) => TraitBook.All.TryGetValue(trait, out TraitInfo info) ? info.Name : string.Empty;
        public string GetDescription(SettlerTrait trait) => TraitBook.All.TryGetValue(trait, out TraitInfo info) ? info.Description : string.Empty;

        // Сначала те, кого в колонии ещё нет: разные соседи интереснее одинаковых
        private List<SettlerTrait> Roll(AI.Settler settler) {
            RaceFlags race = settler.Race == Race.Plants ? RaceFlags.Plants : RaceFlags.Robots;
            Dictionary<SettlerTrait, int> counts = _traits.Where(t => t.Key != null && t.Key.Race == settler.Race).SelectMany(t => t.Value).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            List<SettlerTrait> free = TraitBook.All.Where(t => (t.Value.Races & race) != 0).Select(t => t.Key)
                .OrderBy(t => counts.GetValueOrDefault(t)).ThenBy(_ => Random.value).ToList();
            List<SettlerTrait> traits = new() { free[0] };
            if (Random.value < SecondTraitChance) {
                traits.Add(free.Skip(1).First(t => TraitBook.All[t].Opposite != free[0]));
            }

            return traits;
        }
    }
}
