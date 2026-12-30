namespace Survival {
    // Подходит ли место расе, парой слов: называется худшее из температуры и влажности
    public static class ComfortText {
        public static string GetKey(Comfort comfort, float temperature, float humidity) {
            return (comfort.GetTemperature(temperature), comfort.GetHumidity(humidity)) switch {
                (ComfortLevel.TooLow, _) => "слишком холодно",
                (ComfortLevel.TooHigh, _) => "слишком жарко",
                (_, ComfortLevel.TooHigh) => "слишком сыро",
                (_, ComfortLevel.TooLow) => "слишком сухо",
                (ComfortLevel.Low, _) => "холодновато",
                (ComfortLevel.High, _) => "жарковато",
                (_, ComfortLevel.High) => "сыровато",
                (_, ComfortLevel.Low) => "суховато",
                _ => "удобно"
            };
        }

        public static bool IsGood(Comfort comfort, float temperature, float humidity) => comfort.GetTemperature(temperature) == ComfortLevel.Good && comfort.GetHumidity(humidity) == ComfortLevel.Good;

        public static bool IsBad(Comfort comfort, float temperature, float humidity) {
            return comfort.GetTemperature(temperature) is ComfortLevel.TooLow or ComfortLevel.TooHigh || comfort.GetHumidity(humidity) is ComfortLevel.TooLow or ComfortLevel.TooHigh;
        }
    }
}
