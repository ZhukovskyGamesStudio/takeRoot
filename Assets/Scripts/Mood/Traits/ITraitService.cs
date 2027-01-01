using System.Collections.Generic;

namespace Survival {
    public interface ITraitService : IService {
        IReadOnlyList<SettlerTrait> Get(AI.Settler settler);
        bool Has(AI.Settler settler, SettlerTrait trait);
        string GetName(SettlerTrait trait);
        string GetDescription(SettlerTrait trait);

        // Новичок с заранее известным характером. Без этого характер достаётся случайно при первом вопросе
        void Set(AI.Settler settler, IEnumerable<SettlerTrait> traits);
    }
}
