using System.Collections.Generic;

namespace Survival {
    // Каркас: характеров ещё нет
    public class TraitService : ITraitService {
        private readonly List<SettlerTrait> _none = new();

        public IReadOnlyList<SettlerTrait> Get(AI.Settler settler) => _none;
        public bool Has(AI.Settler settler, SettlerTrait trait) => false;
        public string GetName(SettlerTrait trait) => trait.ToString();
        public string GetDescription(SettlerTrait trait) => string.Empty;
    }
}
