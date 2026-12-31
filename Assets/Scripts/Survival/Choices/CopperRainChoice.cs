namespace Survival {
    // Весной роботы могут позвать медный дождь, который жжёт листья
    public class CopperRainChoice : IChoice {
        private readonly ChoicesConfig _config;
        private readonly ColonyEffects _effects;
        private readonly IWeatherService _weather;

        public CopperRainChoice(ChoicesConfig config, ColonyEffects effects, IWeatherService weather) {
            _config = config;
            _effects = effects;
            _weather = weather;
        }

        public bool CanOffer() => _weather.Season.Value == Season.Spring && !_weather.Weather.Value.IsStrange();

        public SurvivalDialog Create() => new() {
            Title = Localization.Get("Медь в воздухе"),
            Text = Localization.Get("Провода на крыше гудят: рядом ходит медный дождь. Роботы могут подманить его антенной или отогнать.\n\nРоботы: он заряжает и щекочет корпус!\nРастения: он прожигает листья. Все, кто на улице, пострадают."),
            Answers = new[] { Localization.Get("Позвать"), Localization.Get("Отогнать") },
            OnAnswer = Apply
        };

        private void Apply(int answer) {
            if (answer == 0) {
                _weather.Force(WeatherType.CopperRain, _config.CopperRainHours);
                _effects.Charge(_config.CopperRainCharge);
                _effects.Remember(Race.Robots, "сами позвали медный дождь", 6f, _config.MemoryHours);
                _effects.Remember(Race.Plants, "просили не звать дождь", -5f, _config.MemoryHours);
                return;
            }

            _weather.Force(WeatherType.Clear, _config.ClearHours);
            _effects.Remember(Race.Plants, "небо осталось чистым", 5f, _config.MemoryHours);
            _effects.Remember(Race.Robots, "медный дождь отогнали", -5f, _config.MemoryHours);
        }
    }
}
