namespace LevelGeneration {
    // Какой уровень открыть: выбирается в меню до загрузки игровой сцены
    public static class LevelSelection {
        public static LevelType Type { get; private set; } = LevelType.DrawnCity;
        public static int CitySeed { get; private set; }

        // Номера кварталов сгенерированного города
        public static int[] Blocks { get; private set; } = new int[0];

        public static void SelectDrawnCity() {
            Type = LevelType.DrawnCity;
        }

        public static void SelectBlocks(int citySeed, int[] blocks) {
            Type = LevelType.CityBlocks;
            CitySeed = citySeed;
            Blocks = blocks;
        }
    }

    public enum LevelType {
        DrawnCity,
        CityBlocks
    }
}
