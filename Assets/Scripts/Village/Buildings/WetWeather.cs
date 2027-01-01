namespace Survival {
    public static class WetWeather {
        // С неба падает вода, которую можно собрать
        public static bool IsWet(this WeatherType weather) => weather is WeatherType.Rain or WeatherType.Downpour or WeatherType.CopperRain or WeatherType.Snow or WeatherType.Blizzard;
    }
}
