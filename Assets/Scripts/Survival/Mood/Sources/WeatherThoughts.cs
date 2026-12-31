using System.Collections.Generic;
using System.Linq;

namespace Survival {
    public class WeatherThoughts : IThoughtSource {
        private const float WetHours = 3f;

        private readonly IWeatherService _weather;
        private readonly IRoomService _rooms;
        private readonly ITraitService _traits;
        private readonly IMoodService _mood;
        private readonly SurvivalClock _clock;

        public WeatherThoughts(IWeatherService weather, IRoomService rooms, ITraitService traits, IMoodService mood, SurvivalClock clock) {
            _weather = weather;
            _rooms = rooms;
            _traits = traits;
            _mood = mood;
            _clock = clock;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            WeatherType weather = _weather.Weather.Value;
            bool isPlant = settler.Race == Race.Plants, isOutdoors = _rooms.Get(settler.PosOnGrid).IsOutdoors;
            if (isOutdoors) {
                AddOutdoors(settler, thoughts, weather, isPlant);
            }

            switch (weather) {
                case WeatherType.QuietHour:
                    thoughts.Add(new Thought("слишком тихо", -4f));
                    break;
                case WeatherType.SecondMoon when _clock.IsBetween(21f, 5f):
                    thoughts.Add(isPlant ? new Thought("светит вторая луна", 6f) : new Thought("не по себе от второй луны", -3f));
                    break;
                case WeatherType.ReversedSnow:
                    thoughts.Add(new Thought("снег летит вверх", 3f));
                    break;
            }

            if (!_traits.Has(settler, SettlerTrait.Sensitive)) {
                return;
            }

            if (weather.IsStrange()) {
                thoughts.Add(new Thought("явление давит", -8f));
            } else if (_weather.Forecast.Any(f => f.Weather.IsStrange())) {
                thoughts.Add(new Thought("что-то надвигается", -1f, "Скоро странная погода: чуткие чувствуют её заранее."));
            }
        }

        private void AddOutdoors(AI.Settler settler, List<Thought> thoughts, WeatherType weather, bool isPlant) {
            switch (weather) {
                case WeatherType.Clear when isPlant && _weather.Sunlight > 0.5f:
                    thoughts.Add(new Thought("греется на солнце", 3f));
                    break;
                case WeatherType.Rain or WeatherType.Downpour when isPlant:
                    thoughts.Add(new Thought("приятный дождик", 4f));
                    break;
                case WeatherType.Rain or WeatherType.Downpour:
                    _mood.Remember(settler, "вода под корпусом", -8f, WetHours);
                    break;
                case WeatherType.CopperRain:
                    thoughts.Add(isPlant ? new Thought("медный дождь жжёт листья", -12f, "Уведите растения под крышу.") : new Thought("купается в медном дожде", 9f));
                    break;
            }
        }
    }
}
