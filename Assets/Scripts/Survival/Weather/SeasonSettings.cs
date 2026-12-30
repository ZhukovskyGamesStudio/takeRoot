using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [Serializable]
    public class SeasonSettings {
        public Season Season;
        public int Days = 5;

        // Среднее за сутки в начале и в конце сезона и насколько день теплее ночи в каждую сторону
        public float StartTemperature, EndTemperature, DailySwing;
        public float Humidity;
        public float Sun = 1f;

        // Часы
        public float Sunrise = 5.5f, Sunset = 18.5f;
        public Color Tint = Color.white;

        // С неё сезон начинается, чтобы смену времени года было видно сразу
        public WeatherType Opening;
        public List<WeatherChance> Weathers = new();
    }

    [Serializable]
    public struct WeatherChance {
        public WeatherType Weather;
        public float Weight;

        public WeatherChance(WeatherType weather, float weight) {
            Weather = weather;
            Weight = weight;
        }
    }
}
