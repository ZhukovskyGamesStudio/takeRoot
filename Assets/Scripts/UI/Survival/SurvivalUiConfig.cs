using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace Survival {
    // Префаб интерфейса выживания, его иконки и цвета
    [CreateAssetMenu(fileName = "SurvivalUiConfig", menuName = "Scriptable Objects/Survival/SurvivalUiConfig")]
    public class SurvivalUiConfig : ScriptableObject {
        private Dictionary<string, Sprite> _iconsByName;

        [field: SerializeField]
        public SurvivalUiView View { get; private set; }

        [field: SerializeField]
        public DialogWindow Dialog { get; private set; }

        [SerializeField]
        [Tooltip("Ищутся по имени файла: weather_rain, season_winter, trait_loner, work_craft")]
        private List<Sprite> _icons = new();

        [field: Header("Цвета надписей на панелях")]
        [field: SerializeField]
        public Color Text { get; private set; } = new(0.333f, 0.341f, 0.239f);

        [field: SerializeField]
        public Color Good { get; private set; } = new(0.21f, 0.4f, 0.1f);

        [field: SerializeField]
        public Color Bad { get; private set; } = new(0.62f, 0.15f, 0.1f);

        [field: SerializeField]
        public Color Cold { get; private set; } = new(0.13f, 0.31f, 0.56f);

        [field: SerializeField]
        public Color Hot { get; private set; } = new(0.68f, 0.27f, 0.05f);

        [field: SerializeField]
        public Color Strange { get; private set; } = new(0.44f, 0.18f, 0.55f);

        [field: Header("Линзы")]
        [field: SerializeField]
        [field: Tooltip("Не зависит от света")]
        public Material LensMaterial { get; private set; }

        [field: SerializeField]
        public TMP_FontAsset Font { get; private set; }

        [field: SerializeField]
        public ClimateScale Temperature { get; private set; } = ClimateScale.CreateTemperature();

        [field: SerializeField]
        public ClimateScale Humidity { get; private set; } = ClimateScale.CreateHumidity();

        // null, пока иконка не нарисована: место под неё прячется
        public Sprite GetIcon(string name) {
            _iconsByName ??= _icons.Where(i => i != null).GroupBy(i => i.name.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
            return _iconsByName.GetValueOrDefault(name.ToLowerInvariant());
        }

        public Sprite GetIcon(WeatherType weather) => GetIcon("weather_" + weather);
        public Sprite GetIcon(Season season) => GetIcon("season_" + season);
        public Sprite GetIcon(SettlerTrait trait) => GetIcon("trait_" + trait);
        public Sprite GetIcon(WorkType work) => work == WorkType.Clean ? GetIcon(SettlerTrait.Tidy) : GetIcon("work_" + work);

        public Sprite GetRaceIcon(Race race) => GetIcon(race == Race.Plants ? "icon_colony_plants" : "icon_colony_robots");

        public Color GetComfortColor(ComfortLevel level) {
            return level switch {
                ComfortLevel.TooLow or ComfortLevel.Low => Cold,
                ComfortLevel.High or ComfortLevel.TooHigh => Hot,
                _ => Good
            };
        }
    }
}
