namespace Survival {
    public static class WeatherExtensions {
        public static bool IsStrange(this WeatherType weather) => weather >= WeatherType.QuietHour;

        public static string GetNameKey(this Season season) => season switch {
            Season.Summer => "лето",
            Season.Autumn => "осень",
            Season.Winter => "зима",
            _ => "весна"
        };

        public static string GetNameKey(this WeatherType weather) => weather switch {
            WeatherType.Clear => "ясно",
            WeatherType.Cloudy => "облачно",
            WeatherType.Rain => "дождь",
            WeatherType.Downpour => "ливень",
            WeatherType.Fog => "туман",
            WeatherType.Heat => "жара",
            WeatherType.Frost => "заморозок",
            WeatherType.Snow => "снег",
            WeatherType.Blizzard => "метель",
            WeatherType.QuietHour => "тихий час",
            WeatherType.SecondMoon => "вторая луна",
            WeatherType.CopperRain => "медный дождь",
            _ => "обратный снег"
        };
    }
}
