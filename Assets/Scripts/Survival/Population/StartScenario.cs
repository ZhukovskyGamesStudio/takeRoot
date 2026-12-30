using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Кто и с чем начинает партию в сгенерированной клетке
    public class StartScenario {
        private readonly PopulationConfig _config;
        private readonly IPopulationService _population;
        private readonly IResourceManager _resources;
        private readonly HashSet<ResourceType> _known;

        public StartScenario(PopulationConfig config, IPopulationService population, IResourceManager resources, IEnumerable<ResourceType> knownResources) {
            _config = config;
            _population = population;
            _resources = resources;
            _known = knownResources.ToHashSet();
        }

        // Четверо уже стоят на сцене, остальных добираем до списка
        public void Play(StartPlaces places) {
            List<Subrace> missing = _config.StartSettlers.ToList();
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                missing.Remove(settler.Data.names.Subrace);
            }

            foreach (Subrace subrace in missing) {
                Race race = _config.Get(subrace)?.Race ?? Race.None;
                List<Vector2Int> cells = race == Race.Plants ? places.Plants : places.Robots;
                int number = _population.Count(race);
                if (cells.Count > 0) {
                    _population.Spawn(subrace, cells[Mathf.Min(number, cells.Count - 1)], SettlerOrigin.Start);
                }
            }

            Drop(_config.PlantsKit, places.Plants);
            Drop(_config.RobotsKit, places.Robots);
        }

        private void Drop(IEnumerable<ResourceData> kit, List<Vector2Int> cells) {
            if (cells.Count == 0) {
                return;
            }

            Vector2Int center = Vector2Int.RoundToInt(StartPlaces.GetCenter(cells));
            foreach (ResourceData item in kit.Where(i => _known.Contains(i.ResourceType))) {
                _resources.SpawnResource(new Vector3(center.x, center.y), item.ResourceType, item.Amount);
            }
        }
    }
}
