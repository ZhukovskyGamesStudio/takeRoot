using System;
using UnityEngine;

namespace Survival {
    [Serializable]
    public class WeatherSettings {
        public WeatherType Weather;
        public float MinHours = 4f, MaxHours = 8f;

        // В какие часы может начаться
        public float FromHour, ToHour = 24f;

        // Поправка к сезонной
        public float Temperature, Humidity;

        // Не ноль — влажность такая в любой сезон
        public float FixedHumidity;
        public float Sun = 1f;

        // Свет для растений ночью
        public float NightSun;
        public float Wind;
        public Color Tint = Color.white, Glow = Color.black;

        public bool CanStart(float hour) => hour >= FromHour && hour < ToHour;
    }
}
