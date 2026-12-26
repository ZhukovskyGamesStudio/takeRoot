namespace LevelGeneration {
    // Какой уровень открыть: выбирается в меню до загрузки игровой сцены
    public static class LevelSelection {
        public static LevelType Type { get; private set; } = LevelType.City;

        // null — каждый раз новая улица
        public static int? Seed { get; private set; }

        public static void SelectCity() {
            Type = LevelType.City;
            Seed = null;
        }

        public static void SelectStreet(int? seed = null) {
            Type = LevelType.Street;
            Seed = seed;
        }
    }

    public enum LevelType {
        City,
        Street
    }
}
