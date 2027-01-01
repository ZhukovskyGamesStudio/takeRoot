using UnityEngine;

namespace Survival {
    // Условия для растения в любой клетке. В доме их сглаживает комната, а дождь туда не попадает
    public class PlantPlaces : IService {
        private readonly IClimateService _climate;
        private readonly IRoomService _rooms;
        private readonly IWeatherService _weather;

        public PlantPlaces(IClimateService climate, IRoomService rooms, IWeatherService weather) {
            _climate = climate;
            _rooms = rooms;
            _weather = weather;
        }

        public PlantPlace Get(Vector2Int cell) {
            WeatherType weather = _weather.Weather.Value;
            bool isRained = weather.IsRain() && _rooms.Get(cell).IsOutdoors;
            return new PlantPlace { Temperature = _climate.GetTemperature(cell), Light = _climate.GetLight(cell), IsRained = isRained, IsBurned = isRained && weather == WeatherType.CopperRain };
        }
    }
}
