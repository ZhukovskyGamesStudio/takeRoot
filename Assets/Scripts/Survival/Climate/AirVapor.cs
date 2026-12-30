using UnityEngine;

namespace Survival {
    // Сколько воды держит воздух: с улицы зимой она приходит, но в тепле её доля мала, и дома сухо
    public static class AirVapor {
        // Граммов в кубометре при влажности 100 %
        public static float GetFull(float temperature) {
            const float zero = 273.15f, gas = 216.7f;
            float pressure = 6.112f * Mathf.Exp(17.62f * temperature / (243.12f + temperature));
            return gas * pressure / (zero + temperature);
        }

        public static float GetHumidity(float vapor, float temperature) => Mathf.Clamp(vapor / GetFull(temperature) * 100f, 0f, 100f);

        public static float GetVapor(float humidity, float temperature) => humidity / 100f * GetFull(temperature);
    }
}
