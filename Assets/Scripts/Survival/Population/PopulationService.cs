using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Рождает поселенцев только хост. Клиенту их покажет NGO, но событий здесь у него нет: город пока открыт лишь в соло
    public class PopulationService : IPopulationService {
        private readonly PopulationConfig _config;
        private readonly INetworkService _network;
        private readonly SettlerNames _names = new();
        private readonly Dictionary<SettlerOrigin, int> _arrived = new();

        public event Action<AI.Settler> Arrived;
        public event Action<AI.Settler> Died;
        public int DeathsCount { get; private set; }

        public PopulationService(PopulationConfig config, INetworkService network) {
            _config = config;
            _network = network;
        }

        public int Count(Race race) {
            int count = 0;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (settler.Race == race && !settler.Data.Dead) {
                    count++;
                }
            }

            return count;
        }

        public bool HasRoomFor(Race race) => Count(race) < _config.MaxOfRace;
        public int CountArrived(SettlerOrigin origin) => _arrived.GetValueOrDefault(origin);

        public AI.Settler Spawn(Subrace subrace, Vector2Int cell) => Spawn(subrace, cell, SettlerOrigin.Guest);

        public AI.Settler Spawn(Subrace subrace, Vector2Int cell, SettlerOrigin origin) {
            SpeciesConfig species = _config.Get(subrace);
            if (!_network.IsHost || species?.Prefab == null || !HasRoomFor(species.Race)) {
                return null;
            }

            AI.Settler settler = _network.InstantiateAndSpawn(species.Prefab.GetComponent<AI.Settler>(), new Vector3(cell.x, cell.y));
            GiveName(settler);
            _arrived[origin] = CountArrived(origin) + 1;
            Arrived?.Invoke(settler);
            return settler;
        }

        public void GiveName(AI.Settler settler) {
            settler.Data.names.Name = _names.Take();
            settler.UpdateNamesDataClientRpc(settler.Data.names.Name);
        }

        public void ReportDeath(AI.Settler settler, AI.DeathCause cause) {
            DeathsCount++;
            Died?.Invoke(settler);
        }
    }
}
