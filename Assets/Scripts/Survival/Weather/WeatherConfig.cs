using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "WeatherConfig", menuName = "Scriptable Objects/Survival/WeatherConfig")]
    public class WeatherConfig : ScriptableObject {
        // По порядку в году. Дни подобраны под одну партию: лето на обустройство, осень на подготовку, зима на проверку
        [field: SerializeField]
        public List<SeasonSettings> Seasons { get; private set; } = new() {
            new SeasonSettings {
                Season = Season.Summer, Days = 6, StartTemperature = 22f, EndTemperature = 19f, DailySwing = 5f, Humidity = 48f, Sun = 1f, Sunrise = 4.5f, Sunset = 20.5f, Tint = Color.white, Opening = WeatherType.Clear,
                Weathers = new List<WeatherChance> { new(WeatherType.Clear, 45), new(WeatherType.Cloudy, 22), new(WeatherType.Rain, 13), new(WeatherType.Downpour, 6), new(WeatherType.Fog, 5), new(WeatherType.Heat, 12) }
            },
            new SeasonSettings {
                Season = Season.Autumn, Days = 5, StartTemperature = 12.5f, EndTemperature = 1.5f, DailySwing = 4f, Humidity = 72f, Sun = 0.8f, Sunrise = 6.5f, Sunset = 17.5f, Tint = new Color(1f, 0.95f, 0.86f), Opening = WeatherType.Rain,
                Weathers = new List<WeatherChance> { new(WeatherType.Clear, 18), new(WeatherType.Cloudy, 25), new(WeatherType.Rain, 28), new(WeatherType.Downpour, 12), new(WeatherType.Fog, 10), new(WeatherType.Frost, 22) }
            },
            new SeasonSettings {
                Season = Season.Winter, Days = 6, StartTemperature = -3f, EndTemperature = -8f, DailySwing = 3.5f, Humidity = 78f, Sun = 0.6f, Sunrise = 8.2f, Sunset = 16.5f, Tint = new Color(0.97f, 0.98f, 1f), Opening = WeatherType.Snow,
                Weathers = new List<WeatherChance> { new(WeatherType.Clear, 22), new(WeatherType.Cloudy, 20), new(WeatherType.Snow, 34), new(WeatherType.Blizzard, 12), new(WeatherType.Fog, 4), new(WeatherType.Frost, 20) }
            },
            new SeasonSettings {
                Season = Season.Spring, Days = 4, StartTemperature = 2f, EndTemperature = 15f, DailySwing = 5f, Humidity = 60f, Sun = 0.9f, Sunrise = 6f, Sunset = 19f, Tint = new Color(1f, 1f, 0.97f), Opening = WeatherType.Clear,
                Weathers = new List<WeatherChance> { new(WeatherType.Clear, 35), new(WeatherType.Cloudy, 25), new(WeatherType.Rain, 20), new(WeatherType.Downpour, 6), new(WeatherType.Fog, 8), new(WeatherType.Frost, 8) }
            }
        };

        [field: SerializeField]
        public List<WeatherSettings> Weathers { get; private set; } = new() {
            new WeatherSettings { Weather = WeatherType.Clear, MinHours = 5f, MaxHours = 11f, Temperature = 1f, Humidity = -8f, Sun = 1f, Wind = 0.15f, Tint = Color.white },
            new WeatherSettings { Weather = WeatherType.Cloudy, MinHours = 4f, MaxHours = 9f, Temperature = -1f, Humidity = 4f, Sun = 0.65f, Wind = 0.3f, Tint = new Color(0.87f, 0.89f, 0.93f) },
            new WeatherSettings { Weather = WeatherType.Rain, MinHours = 3f, MaxHours = 7f, Temperature = -3f, FixedHumidity = 93f, Sun = 0.45f, Wind = 0.4f, Tint = new Color(0.74f, 0.79f, 0.87f) },
            new WeatherSettings { Weather = WeatherType.Downpour, MinHours = 1.5f, MaxHours = 3.5f, Temperature = -4f, FixedHumidity = 98f, Sun = 0.25f, Wind = 0.7f, Tint = new Color(0.55f, 0.61f, 0.72f) },
            new WeatherSettings { Weather = WeatherType.Fog, MinHours = 3f, MaxHours = 6f, FromHour = 1f, ToHour = 8f, Temperature = -1f, FixedHumidity = 97f, Sun = 0.4f, Tint = new Color(0.85f, 0.88f, 0.9f) },
            new WeatherSettings { Weather = WeatherType.Heat, MinHours = 6f, MaxHours = 9f, FromHour = 9f, ToHour = 13f, Temperature = 8f, Humidity = -18f, Sun = 1f, Tint = new Color(1f, 0.95f, 0.8f) },
            new WeatherSettings { Weather = WeatherType.Frost, MinHours = 8f, MaxHours = 11f, FromHour = 19f, ToHour = 24f, Temperature = -5f, Humidity = -5f, Sun = 0.9f, Tint = new Color(0.86f, 0.95f, 1.05f) },
            new WeatherSettings { Weather = WeatherType.Snow, MinHours = 4f, MaxHours = 9f, Temperature = 0f, Humidity = 8f, Sun = 0.5f, Wind = 0.25f, Tint = new Color(0.8f, 0.83f, 0.87f) },
            new WeatherSettings { Weather = WeatherType.Blizzard, MinHours = 3f, MaxHours = 6f, Temperature = -3f, Humidity = 10f, Sun = 0.25f, Wind = 1f, Tint = new Color(0.7f, 0.74f, 0.8f) },
            new WeatherSettings { Weather = WeatherType.QuietHour, MinHours = 3f, MaxHours = 4f, Sun = 0.6f, Tint = new Color(0.8f, 0.82f, 0.85f) },
            new WeatherSettings { Weather = WeatherType.SecondMoon, MinHours = 7f, MaxHours = 8f, FromHour = 20f, ToHour = 23f, Sun = 0.9f, NightSun = 0.55f, Tint = new Color(0.86f, 0.92f, 1.05f), Glow = new Color(0.42f, 0.5f, 0.86f) },
            new WeatherSettings { Weather = WeatherType.CopperRain, MinHours = 3f, MaxHours = 5f, Temperature = 1f, FixedHumidity = 80f, Sun = 0.5f, Wind = 0.2f, Tint = new Color(0.94f, 0.88f, 0.76f) },
            new WeatherSettings { Weather = WeatherType.ReversedSnow, MinHours = 4f, MaxHours = 6f, Temperature = -1f, Sun = 0.6f, Tint = new Color(0.72f, 0.74f, 0.82f) }
        };

        // «Явление» просыпается не сразу и не каждый день
        [field: Header("Странные погоды"), SerializeField]
        public float FirstStrangeHour { get; private set; } = 66f;

        [field: SerializeField]
        public Vector2 HoursBetweenStrange { get; private set; } = new(80f, 125f);

        [field: Header("Снег и лужи"), SerializeField]
        [field: Tooltip("Доля покрова за час")]
        public float SnowPerHour { get; private set; } = 0.1f;

        [field: SerializeField]
        public float BlizzardPerHour { get; private set; } = 0.2f;

        [field: SerializeField]
        [field: Tooltip("Доля покрова за час на каждый градус тепла")]
        public float MeltPerDegree { get; private set; } = 0.012f;

        [field: SerializeField]
        public float WinterSnow { get; private set; } = 0.8f;

        [field: SerializeField]
        public float WetPerHour { get; private set; } = 0.6f;

        [field: SerializeField]
        public float DryPerHour { get; private set; } = 0.12f;

        [field: Header("Плавность"), SerializeField]
        [field: Tooltip("За столько игровых часов новая погода берёт своё")]
        public float ChangeHours { get; private set; } = 0.7f;

        public SeasonSettings Get(Season season) => Seasons.Find(s => s.Season == season);

        public WeatherSettings Get(WeatherType weather) => Weathers.Find(w => w.Weather == weather);
    }
}
