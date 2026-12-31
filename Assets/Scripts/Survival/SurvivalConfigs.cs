using UnityEngine;

namespace Survival {
    // Настройки выживания: по одному файлу на систему в Resources/Configs/Survival
    public class SurvivalConfigs {
        public ClimateConfig Climate { get; } = Load<ClimateConfig>();
        public WeatherConfig Weather { get; } = Load<WeatherConfig>();
        public MoodConfig Mood { get; } = Load<MoodConfig>();
        public LootConfig Loot { get; } = Load<LootConfig>();
        public CityDecayConfig CityDecay { get; } = Load<CityDecayConfig>();
        public PopulationConfig Population { get; } = Load<PopulationConfig>();
        public DenConfig Den { get; } = Load<DenConfig>();
        public CrowdConfig Crowd { get; } = Load<CrowdConfig>();
        public AnomalyConfig Anomaly { get; } = Load<AnomalyConfig>();
        public SurvivalUiConfig Ui { get; } = Load<SurvivalUiConfig>();
        public GoalsConfig Goals { get; } = Load<GoalsConfig>();
        public ChoicesConfig Choices { get; } = Load<ChoicesConfig>();

        // Без файла работают значения по умолчанию из кода
        private static T Load<T>() where T : ScriptableObject {
            T config = Resources.Load<T>("Configs/Survival/" + typeof(T).Name);
            return config != null ? config : ScriptableObject.CreateInstance<T>();
        }
    }
}
