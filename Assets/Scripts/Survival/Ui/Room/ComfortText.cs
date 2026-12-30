using System.Collections.Generic;

namespace Survival {
    // Подходит ли место расе, парой слов. Плохое называется всё сразу: согрев сухую комнату, игрок не должен гадать, что ещё не так
    public static class ComfortText {
        public static string Get(Comfort comfort, float temperature, float humidity) {
            ComfortLevel heat = comfort.GetTemperature(temperature), damp = comfort.GetHumidity(humidity);
            if (IsBad(comfort, temperature, humidity)) {
                List<string> parts = new();
                AddPart(parts, heat, "слишком холодно", "слишком жарко");
                AddPart(parts, damp, "слишком сухо", "слишком сыро");
                return string.Join(", ", parts);
            }

            return Localization.Get((heat, damp) switch {
                (ComfortLevel.Low, _) => "холодновато",
                (ComfortLevel.High, _) => "жарковато",
                (_, ComfortLevel.High) => "сыровато",
                (_, ComfortLevel.Low) => "суховато",
                _ => "удобно"
            });
        }

        public static bool IsGood(Comfort comfort, float temperature, float humidity) => comfort.GetTemperature(temperature) == ComfortLevel.Good && comfort.GetHumidity(humidity) == ComfortLevel.Good;

        public static bool IsBad(Comfort comfort, float temperature, float humidity) => IsBad(comfort.GetTemperature(temperature)) || IsBad(comfort.GetHumidity(humidity));

        private static bool IsBad(ComfortLevel level) => level is ComfortLevel.TooLow or ComfortLevel.TooHigh;

        private static void AddPart(List<string> parts, ComfortLevel level, string tooLowKey, string tooHighKey) {
            if (IsBad(level)) {
                parts.Add(Localization.Get(level == ComfortLevel.TooLow ? tooLowKey : tooHighKey));
            }
        }
    }
}
