using UnityEngine;

namespace Survival {
    // Границы удобства расы с поправкой на характер
    public class SettlerComfort {
        private const float FreezingShift = 4f, FreezingHeat = 6f;
        private const float ColdLoverMin = 15f, ColdLoverMax = 4f;

        // Сырость, от которой робот ржавеет
        private const float RustHumidity = 85f;

        private readonly ITraitService _traits;
        private readonly IClimateService _climate;
        private readonly IWeatherService _weather;
        private readonly IRoomService _rooms;

        public SettlerComfort(ITraitService traits, IClimateService climate, IWeatherService weather, IRoomService rooms) {
            _traits = traits;
            _climate = climate;
            _weather = weather;
            _rooms = rooms;
        }

        public bool IsRaining => _weather.Weather.Value is WeatherType.Rain or WeatherType.Downpour;

        public (float min, float max) GetComfort(AI.Settler settler) {
            Comfort race = Comfort.Get(settler.Race);
            return Shift(settler, race.ComfortMin, race.ComfortMax);
        }

        public (float min, float max) GetBearable(AI.Settler settler) {
            Comfort race = Comfort.Get(settler.Race);
            return Shift(settler, race.BearableMin, race.BearableMax);
        }

        public (float min, float max) GetDanger(AI.Settler settler) {
            Comfort race = Comfort.Get(settler.Race);
            return Shift(settler, race.DangerMin, race.DangerMax);
        }

        private (float min, float max) Shift(AI.Settler settler, float min, float max) {
            if (_traits.Has(settler, SettlerTrait.Freezing)) {
                return (min + FreezingShift, max + FreezingHeat);
            }

            return _traits.Has(settler, SettlerTrait.ColdLover) ? (min - ColdLoverMin, max - ColdLoverMax) : (min, max);
        }

        public (float min, float max) GetHumidity(AI.Settler settler) {
            // Растению, которое любит сухость, хорошо там же, где роботам
            Comfort race = Comfort.Get(_traits.Has(settler, SettlerTrait.LovesDry) ? Race.Robots : settler.Race);
            return (race.HumidityMin, race.HumidityMax);
        }

        // Насколько воздух влажнее удобного. Меньше нуля — суше
        public float GetHumidityExcess(AI.Settler settler) => GetHumidityExcess(settler, _climate.GetHumidity(settler.PosOnGrid));

        public float GetHumidityExcess(AI.Settler settler, float humidity) {
            (float min, float max) = GetHumidity(settler);
            return humidity > max ? humidity - max : Mathf.Min(0f, humidity - min);
        }

        public bool IsTooDamp(AI.Settler settler) => _climate.GetHumidity(settler.PosOnGrid) > RustHumidity;

        public bool IsInRain(AI.Settler settler) => IsRaining && _rooms.Get(settler.PosOnGrid).IsOutdoors;

        // Насколько место подходит по воздуху, свету и крыше: ноль — идеально, дальше хуже
        public float GetPenalty(AI.Settler settler, Vector2Int cell, bool isOutdoors) {
            float temperature = _climate.GetTemperature(cell);
            (float min, float max) = GetComfort(settler);
            (float bearableMin, float bearableMax) = GetBearable(settler);
            float penalty = GetExcess(temperature, min, max) + GetExcess(temperature, bearableMin, bearableMax) * 3f;
            penalty += Mathf.Abs(GetHumidityExcess(settler, _climate.GetHumidity(cell))) * 0.1f;
            if (isOutdoors) {
                penalty += settler.Race == Race.Robots ? IsRaining ? 30f : 3f : _weather.Weather.Value == WeatherType.CopperRain ? 30f : 0f;
            }

            return penalty;
        }

        private static float GetExcess(float value, float min, float max) => value < min ? min - value : Mathf.Max(0f, value - max);
    }
}
