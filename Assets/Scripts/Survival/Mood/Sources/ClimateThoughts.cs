using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Температура и влажность места
    public class ClimateThoughts : IThoughtSource {
        private readonly SettlerComfort _comfort;
        private readonly IClimateService _climate;
        private readonly ITraitService _traits;

        public ClimateThoughts(SettlerComfort comfort, IClimateService climate, ITraitService traits) {
            _comfort = comfort;
            _climate = climate;
            _traits = traits;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            Vector2Int cell = settler.PosOnGrid;
            float temperature = _climate.GetTemperature(cell);
            thoughts.Add(GetTemperature(settler, temperature));
            if (_traits.Has(settler, SettlerTrait.ColdLover) && temperature < 0f) {
                thoughts.Add(new Thought("бодрящий мороз", 6f));
            }

            thoughts.Add(GetHumidity(settler, _climate.GetHumidity(cell)));
        }

        private Thought GetTemperature(AI.Settler settler, float temperature) {
            bool isPlant = settler.Race == Race.Plants;
            (float min, float max) = _comfort.GetComfort(settler);
            if (temperature >= min && temperature <= max) {
                return new Thought(isPlant ? "приятное тепло" : "приятная прохлада", 4f);
            }

            (float dangerMin, float dangerMax) = _comfort.GetDanger(settler);
            (float bearableMin, float bearableMax) = _comfort.GetBearable(settler);
            if (temperature < min) {
                string hint = isPlant ? "Поставьте печку, утеплите окна или перенесите постель в тепло." : "Роботу нужно место потеплее.";
                return temperature < dangerMin ? new Thought(isPlant ? "замерзает" : "коченеет", -14f, hint) :
                    temperature < bearableMin ? new Thought("холодно", -9f, hint) : new Thought("прохладно", -Mathf.Lerp(1f, 5f, Mathf.InverseLerp(min, bearableMin, temperature)), hint);
            }

            string coolHint = isPlant ? "Нужно место попрохладнее: тень или подвал." : "Уберите станки и печку подальше или переселите в подвал.";
            return temperature > dangerMax ? new Thought(isPlant ? "сохнет от жары" : "перегревается", -14f, coolHint) :
                temperature > bearableMax ? new Thought("жарко", -9f, coolHint) : new Thought("тепловато", -Mathf.Lerp(1f, 5f, Mathf.InverseLerp(max, bearableMax, temperature)), coolHint);
        }

        private Thought GetHumidity(AI.Settler settler, float humidity) {
            float excess = _comfort.GetHumidityExcess(settler, humidity);
            if (excess == 0f) {
                return new Thought(settler.Race == Race.Plants && !_traits.Has(settler, SettlerTrait.LovesDry) ? "влажный воздух" : "сухой и чистый воздух", 2f);
            }

            float value = -Mathf.Lerp(1f, 8f, Mathf.Abs(excess) / 45f);
            return excess < 0f ? new Thought("пересохший воздух", value, "Поставьте увлажнитель или таз с водой на батарею.") :
                new Thought("сырость", value, "Осушите комнату или найдите другую: вода может идти из открытого проёма.");
        }
    }
}
