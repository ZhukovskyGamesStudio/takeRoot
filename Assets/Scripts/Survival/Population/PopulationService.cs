using System;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Каркас: новых поселенцев ещё никто не создаёт
    public class PopulationService : IPopulationService {
        private const int MaxOfRace = 25;

        public event Action<AI.Settler> Arrived;
        public event Action<AI.Settler> Died;

        public int Count(Race race) => ActiveObjects<AI.Settler>.All.Count(s => s.Race == race && !s.Data.Dead);
        public bool HasRoomFor(Race race) => Count(race) < MaxOfRace;
        public AI.Settler Spawn(Subrace subrace, Vector2Int cell) => null;
    }
}
