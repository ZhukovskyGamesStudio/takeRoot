using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Раз в несколько дней к дому выходит чужой поселенец и остаётся жить
    public class GuestService : IGuestService, IUpdatable {
        private readonly PopulationConfig _config;
        private readonly IPopulationService _population;
        private readonly INetworkService _network;
        private readonly IUpdateService _update;
        private readonly StartPlaces _places;
        private readonly GameClock _time;
        private int _nextDay;

        // places == null на нарисованной карте: там гостей присылает OccurenceService
        public GuestService(PopulationConfig config, IPopulationService population, INetworkService network, IUpdateService update, StartPlaces places, GameClock time) {
            _config = config;
            _population = population;
            _network = network;
            _update = update;
            _places = places;
            _time = time;
            _nextDay = config.FirstGuestDay;
            if (places != null) {
                update.Register(this);
            }
        }

        public void Update() {
            if (_time.Day < _nextDay || !_network.IsHost) {
                return;
            }

            _nextDay = _time.Day + Random.Range(_config.DaysBetweenGuests.x, _config.DaysBetweenGuests.y + 1);
            Invite();
        }

        // Приходит тот, кого в поселении меньше
        public void Invite() {
            int plants = _population.Count(Race.Plants), robots = _population.Count(Race.Robots);
            Race race = plants <= robots ? Race.Plants : Race.Robots;
            if (plants + robots == 0 || !_population.HasRoomFor(race) || _places.Approach.Count == 0) {
                return;
            }

            List<SpeciesConfig> species = _config.Species.Where(s => s.Race == race).ToList();
            Subrace subrace = species[Random.Range(0, species.Count)].Subrace;
            _population.Spawn(subrace, _places.Approach[Random.Range(0, _places.Approach.Count)], SettlerOrigin.Guest);
        }

        public void Dispose() {
            _update.Unregister(this);
        }
    }
}
