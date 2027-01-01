using System.Collections.Generic;

namespace Survival {
    // Телевизор, патефон и своя зарядка
    public class LeisureThoughts : IThoughtSource {
        private const float RememberHours = 5f, ChargeHours = 14f;

        private readonly IRoomService _rooms;
        private readonly IMoodService _mood;

        public LeisureThoughts(IRoomService rooms, IMoodService mood) {
            _rooms = rooms;
            _mood = mood;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            IReadOnlyList<ILeisurePlace> places = ActiveObjects<ILeisurePlace>.All;
            for (int i = 0; i < places.Count; i++) {
                if (LeisureHelper.IsEnjoying(settler, places[i], _rooms)) {
                    _mood.Remember(settler, places[i].ThoughtKey, places[i].ThoughtValue, RememberHours);
                }
            }

            // Розетка в чужой квартире не своя: своя — то, что построили сами
            if (settler.Data.needs.Value.SatietyData.isDrinking && settler.Data.targets.ElectricitySource.Exists() && settler.Data.targets.ElectricitySource is not HouseSocket) {
                _mood.Remember(settler, "своя зарядка", 4f, ChargeHours);
            }
        }
    }
}
