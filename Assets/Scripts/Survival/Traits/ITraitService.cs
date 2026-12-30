using System.Collections.Generic;

namespace Survival {
    public interface ITraitService : IService {
        IReadOnlyList<SettlerTrait> Get(AI.Settler settler);
        bool Has(AI.Settler settler, SettlerTrait trait);
        string GetName(SettlerTrait trait);
        string GetDescription(SettlerTrait trait);
    }
}
