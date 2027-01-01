using System.Collections.Generic;

namespace Survival {
    // Станция, которая вместо рецептов делает одно своё дело: растит росток или чинит робота.
    // Материалы носят и у станции работают те же поселенцы и той же дорогой, что у верстака
    public interface IStationProject {
        bool CanWork { get; }

        // Работа — полив: на каждый удар уходит вода
        bool NeedsWater => false;

        // Один удар мастера
        void Work();
        IReadOnlyList<IHouseSwitch> Switches { get; }
    }
}
