namespace Survival {
    // Границы удобства рас. Одно место для мыслей, карточки помещения и линз, чтобы числа не разошлись
    public class Comfort {
        private static readonly Comfort Plants = new() {
            ComfortMin = 18f, ComfortMax = 28f, BearableMin = 10f, BearableMax = 34f, DangerMin = 3f, DangerMax = 40f,
            HumidityMin = 50f, HumidityMax = 90f, HumidityBearableMin = 30f, HumidityBearableMax = 100f
        };

        private static readonly Comfort Robots = new() {
            ComfortMin = 2f, ComfortMax = 16f, BearableMin = -15f, BearableMax = 24f, DangerMin = -30f, DangerMax = 32f,
            HumidityMin = 10f, HumidityMax = 50f, HumidityBearableMin = 0f, HumidityBearableMax = 70f
        };

        // Градусы. За Danger поселенцу становится плохо
        public float ComfortMin { get; private set; }
        public float ComfortMax { get; private set; }
        public float BearableMin { get; private set; }
        public float BearableMax { get; private set; }
        public float DangerMin { get; private set; }
        public float DangerMax { get; private set; }

        // Проценты
        public float HumidityMin { get; private set; }
        public float HumidityMax { get; private set; }
        public float HumidityBearableMin { get; private set; }
        public float HumidityBearableMax { get; private set; }

        public static Comfort Get(Race race) => race == Race.Plants ? Plants : Robots;

        public ComfortLevel GetTemperature(float degrees) => GetLevel(degrees, BearableMin, ComfortMin, ComfortMax, BearableMax);

        public ComfortLevel GetHumidity(float percent) => GetLevel(percent, HumidityBearableMin, HumidityMin, HumidityMax, HumidityBearableMax);

        private static ComfortLevel GetLevel(float value, float bearableMin, float min, float max, float bearableMax) {
            if (value < min) {
                return value < bearableMin ? ComfortLevel.TooLow : ComfortLevel.Low;
            }

            return value <= max ? ComfortLevel.Good : value <= bearableMax ? ComfortLevel.High : ComfortLevel.TooHigh;
        }
    }
}
