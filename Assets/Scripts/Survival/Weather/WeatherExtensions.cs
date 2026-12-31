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

        // Чем погода полезна и опасна расам
        public static string GetHintKey(this WeatherType weather) => weather switch {
            WeatherType.Clear => "Растениям хватает света.",
            WeatherType.Cloudy => "Света меньше, растения растут медленнее.",
            WeatherType.Rain => "Роботы под дождём ржавеют, растения не хотят пить.",
            WeatherType.Downpour => "Роботам пора под крышу: ржавчина.",
            WeatherType.Fog => "Сыро и темно: роботам лучше в сухую комнату.",
            WeatherType.Heat => "Роботы перегреваются, в подвале прохладно.",
            WeatherType.Frost => "Растениям нужна тёплая комната.",
            WeatherType.Snow => "Растениям на улице не выжить. Роботам холод приятен.",
            WeatherType.Blizzard => "Дома быстро остывают, нужна печка.",
            WeatherType.QuietHour => "Ни звука, ни ветра. Спится плохо.",
            WeatherType.SecondMoon => "Ночью светло, растения не спят и растут.",
            WeatherType.CopperRain => "Роботам приятно, растения обжигает.",
            _ => "Снег летит вверх, в домах теплее."
        };
    }
}
