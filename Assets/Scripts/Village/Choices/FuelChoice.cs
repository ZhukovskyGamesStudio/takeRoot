namespace Survival {
    // Последний уголь: растениям в печку или роботам в генератор
    public class FuelChoice : IChoice {
        private static readonly ResourceType[] Fuels = { ResourceType.Coal, ResourceType.Biofuel };

        private readonly ChoicesConfig _config;
        private readonly ColonyState _colony;
        private readonly ColonyEffects _effects;
        private readonly IWeatherService _weather;

        public FuelChoice(ChoicesConfig config, ColonyState colony, ColonyEffects effects, IWeatherService weather) {
            _config = config;
            _colony = colony;
            _effects = effects;
            _weather = weather;
        }

        public bool CanOffer() => _weather.Season.Value == Season.Winter && _effects.HasBatteries && _colony.FindBedroom(Race.Plants) != null && _effects.CountStored(Fuels) >= _config.FuelPortion;

        public SurvivalDialog Create() => new() {
            Title = Localization.Get("Спор об угле"),
            Text = Localization.Get("Ночью сильно похолодает. На складе топлива: {0}, и одну охапку ({1}) можно сжечь прямо сейчас. Вопрос — для кого.\n\nРастения: без жаркой печки мы простынем.\nРоботы: без тока мы встанем посреди двора.",
                _effects.CountStored(Fuels), _config.FuelPortion),
            Answers = new[] { Localization.Get("В печку"), Localization.Get("В генератор"), Localization.Get("Поровну"), Localization.Get("Поберечь") },
            OnAnswer = Apply
        };

        private void Apply(int answer) {
            if (answer == 3) {
                _effects.RememberAll("сидим на голодном пайке", -3f, _config.MemoryHours);
                return;
            }

            float share = answer == 2 ? 0.5f : 1f;
            _effects.Take(_config.FuelPortion, Fuels);
            if (answer != 1) {
                _effects.Warm(Race.Plants, "жарко натоплено", _config.FuelHeat * share, _config.PlantsLimit, _config.FuelHours);
            }

            if (answer != 0) {
                _effects.Charge(_config.FuelCharge * share);
            }

            if (answer == 0) {
                _effects.Remember(Race.Plants, "натопили от души", 6f, _config.MemoryHours);
                _effects.Remember(Race.Robots, "уголь достался растениям", -5f, _config.MemoryHours);
            } else if (answer == 1) {
                _effects.Remember(Race.Robots, "батареи полны", 6f, _config.MemoryHours);
                _effects.Remember(Race.Plants, "уголь достался роботам", -5f, _config.MemoryHours);
            }
        }
    }
}
