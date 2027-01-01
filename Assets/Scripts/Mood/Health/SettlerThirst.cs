using CodeBase.Services;

namespace Survival {
    // Как быстро уходят вода и заряд: на жаре растение сохнет, на морозе садится батарея, а дождь растение поит
    public class SettlerThirst {
        private const float DryLoverThirst = 0.5f;
        private const float RainDrink = -3f;

        private IClimateService _climate;
        private ITraitService _traits;
        private IRoomService _rooms;
        private IWeatherService _weather;
        private MoodConfig _config;

        // Множитель обычного расхода. Меньше нуля — запас растёт
        public float Get(AI.Settler settler) {
            _climate ??= ServiceLocator.Container.Single<IClimateService>();
            _traits ??= ServiceLocator.Container.Single<ITraitService>();
            _rooms ??= ServiceLocator.Container.Single<IRoomService>();
            _weather ??= ServiceLocator.Container.Single<IWeatherService>();
            _config ??= ServiceLocator.Container.Single<IConfigsProvider>().Get<MoodConfig>();

            Comfort comfort = Comfort.Get(settler.Race);
            ComfortLevel level = comfort.GetTemperature(_climate.GetTemperature(settler.PosOnGrid));
            if (settler.Race == Race.Robots) {
                return level == ComfortLevel.TooLow ? _config.ExtremeThirst : 1f;
            }

            if (_weather.Weather.Value is WeatherType.Rain or WeatherType.Downpour && _rooms.Get(settler.PosOnGrid).IsOutdoors) {
                return RainDrink;
            }

            float thirst = _traits.Has(settler, SettlerTrait.LovesDry) ? DryLoverThirst : 1f;
            return level == ComfortLevel.TooHigh ? thirst * _config.ExtremeThirst : thirst;
        }
    }
}
