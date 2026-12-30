using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SettlersService : ISettlersService {
    // Погибшие выключены, поэтому здесь только живые, вместе с теми, кто пришёл по ходу партии
    private static IReadOnlyList<AI.Settler> Settlers => ActiveObjects<AI.Settler>.All;

    public AI.Settler GetSettlerInArea(Rect area) {
        return Settlers.FirstOrDefault(s => area.Contains(s.transform.position));
    }

    public List<AI.Settler> MySettlers(Race myRace) {
        return Settlers.Where(s => s.Data.names.Race == myRace).ToList();
    }

    public List<AI.Settler> AllSettlers() {
        return Settlers.ToList();
    }
}
