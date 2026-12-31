namespace Survival {
    // «Явление» греет дом снизу: растениям радость, роботам баня
    public class WarmBreathChoice : IChoice {
        private const string HeatName = "тепло из-под пола";

        private readonly ChoicesConfig _config;
        private readonly ColonyState _colony;
        private readonly ColonyEffects _effects;
        private readonly IWeatherService _weather;

        public WarmBreathChoice(ChoicesConfig config, ColonyState colony, ColonyEffects effects, IWeatherService weather) {
            _config = config;
            _colony = colony;
            _effects = effects;
            _weather = weather;
        }

        public bool CanOffer() {
            Room plants = _colony.FindBedroom(Race.Plants), robots = _colony.FindBedroom(Race.Robots);
            return _weather.Season.Value == Season.Winter && plants != null && robots != null && plants != robots;
        }

        public SurvivalDialog Create() {
            bool hasPlanks = _effects.CountStored(ResourceType.Planks) >= _config.BreathPlanks;
            return new SurvivalDialog {
                Title = Localization.Get("Тепло из-под пола"),
                Text = Localization.Get("В подвале треснула стена, и оттуда дышит жаром, хотя котельная давно молчит. Печка могла бы отдохнуть двое суток.\n\nРастения: пускайте, это же лето!\nРоботы: у нас в комнате будет баня.")
                    + "\n\n" + Localization.Get(hasPlanks ? "Можно отвести тепло коробом только к растениям, на это уйдёт досок: {0}." : "Отвести тепло коробом только к растениям не выйдет: нужно досок {0}.", _config.BreathPlanks),
                Answers = hasPlanks
                    ? new[] { Localization.Get("Впустить"), Localization.Get("Заделать"), Localization.Get("Сделать короб") }
                    : new[] { Localization.Get("Впустить"), Localization.Get("Заделать") },
                OnAnswer = Apply
            };
        }

        private void Apply(int answer) {
            if (answer == 1) {
                _effects.Remember(Race.Robots, "отстояли прохладу", 4f, _config.MemoryHours);
                _effects.Remember(Race.Plants, "лето замуровали", -5f, _config.MemoryHours);
                return;
            }

            _effects.Warm(Race.Plants, HeatName, _config.BreathHeat, _config.PlantsLimit, _config.BreathHours);
            _effects.Remember(Race.Plants, "тёплый пол посреди зимы", 6f, _config.MemoryHours);
            if (answer == 0) {
                _effects.Warm(Race.Robots, HeatName, _config.BreathHeat, _config.RobotsLimit, _config.BreathHours);
                _effects.Remember(Race.Robots, "дома баня", -5f, _config.MemoryHours);
                // Вместе с теплом вырвалось и само «явление»
                _weather.Force(WeatherType.ReversedSnow, _config.ReversedSnowHours);
            } else {
                _effects.Take(_config.BreathPlanks, ResourceType.Planks);
            }
        }
    }
}
