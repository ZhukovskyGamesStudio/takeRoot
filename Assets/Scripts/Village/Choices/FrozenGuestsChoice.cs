using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Двое просятся из мороза, а тепла и места мало
    public class FrozenGuestsChoice : IChoice {
        private readonly ChoicesConfig _config;
        private readonly ColonyEffects _effects;
        private readonly IWeatherService _weather;
        private readonly IPopulationService _population;
        private readonly List<Vector2Int> _approach;

        public FrozenGuestsChoice(ChoicesConfig config, ColonyEffects effects, IWeatherService weather, IPopulationService population, List<Vector2Int> approach) {
            _config = config;
            _effects = effects;
            _weather = weather;
            _population = population;
            _approach = approach;
        }

        public bool CanOffer() => _weather.Season.Value == Season.Winter && _weather.Weather.Value is WeatherType.Snow or WeatherType.Blizzard or WeatherType.Frost && _approach.Count > 0
            && _population.HasRoomFor(Race.Plants) && _population.HasRoomFor(Race.Robots);

        public SurvivalDialog Create() => new() {
            Title = Localization.Get("Двое на морозе"),
            Text = Localization.Get("К дому вышли двое: суккулент с побелевшими листьями и тостер, у которого садится батарея. Оба просятся внутрь.\n\nРастению нужны тепло, вода и кровать. Роботу — ток и прохлада. Приютить обоих значит потесниться всем."),
            Answers = new[] { Localization.Get("Растение"), Localization.Get("Робота"), Localization.Get("Обоих"), Localization.Get("Никого") },
            OnAnswer = Apply
        };

        private void Apply(int answer) {
            if (answer is 0 or 2) {
                Spawn(Subrace.Succulent);
            }

            if (answer is 1 or 2) {
                Spawn(Subrace.Toster);
            }

            switch (answer) {
                case 0:
                    _effects.Remember(Race.Robots, "робота оставили на морозе", -6f, _config.MemoryHours);
                    break;
                case 1:
                    _effects.Remember(Race.Plants, "растение оставили на морозе", -6f, _config.MemoryHours);
                    break;
                case 2:
                    _effects.RememberAll("в доме стало тесно", -4f, _config.MemoryHours);
                    break;
                default:
                    _effects.RememberAll("прогнали двоих на мороз", -7f, _config.MemoryHours);
                    break;
            }
        }

        private void Spawn(Subrace subrace) => _population.Spawn(subrace, _approach[Random.Range(0, _approach.Count)], SettlerOrigin.Guest);
    }
}
