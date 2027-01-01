using System.Linq;

namespace Survival {
    // Подходит ли место расе, парой слов. Плохое называется всё сразу: согрев сухую комнату, игрок не должен гадать, что ещё не так
    public static class ComfortText {
        public static string Get(Comfort comfort, float temperature, float humidity) {
            if (IsGood(comfort, temperature, humidity)) {
                return Localization.Get("удобно");
            }

            string heat = comfort.GetTemperature(temperature) switch {
                ComfortLevel.TooLow => "слишком холодно",
                ComfortLevel.Low => "холодновато",
                ComfortLevel.High => "жарковато",
                ComfortLevel.TooHigh => "слишком жарко",
                _ => null
            };
            string damp = comfort.GetHumidity(humidity) switch {
                ComfortLevel.TooLow => "слишком сухо",
                ComfortLevel.Low => "суховато",
                ComfortLevel.High => "сыровато",
                ComfortLevel.TooHigh => "слишком сыро",
                _ => null
            };
            return string.Join(", ", new[] { heat, damp }.Where(k => k != null).Select(k => Localization.Get(k)));
        }

        public static bool IsGood(Comfort comfort, float temperature, float humidity) => comfort.GetTemperature(temperature) == ComfortLevel.Good && comfort.GetHumidity(humidity) == ComfortLevel.Good;

        public static bool IsBad(Comfort comfort, float temperature, float humidity) => IsBad(comfort.GetTemperature(temperature)) || IsBad(comfort.GetHumidity(humidity));

        private static bool IsBad(ComfortLevel level) => level is ComfortLevel.TooLow or ComfortLevel.TooHigh;
    }
}
