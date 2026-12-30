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
            WeatherType.Downpour => "Роботам пора под крышу: ржавчина. Воздух сырой даже в домах с открытыми проёмами.",
            WeatherType.Fog => "Сыро и темно: роботам лучше в сухую комнату.",
            WeatherType.Heat => "Роботы перегреваются наверху и на солнце. В подвале прохладно.",
            WeatherType.Frost => "Растениям опасно на улице: нужна тёплая комната.",
            WeatherType.Snow => "Растениям на улице не выжить. Роботам холод приятен.",
            WeatherType.Blizzard => "Дома быстро остывают через открытые проёмы. Растениям нужна печка.",
            WeatherType.QuietHour => "Пропали звуки и ветер. Поселенцы хуже спят.",
            WeatherType.SecondMoon => "Ночью светло: растения не спят и быстро растут.",
            WeatherType.CopperRain => "Роботам приятно, растения обжигает: их лучше увести под крышу.",
            _ => "Снег летит вверх, в домах теплее на пару градусов."
        };
    }
}
