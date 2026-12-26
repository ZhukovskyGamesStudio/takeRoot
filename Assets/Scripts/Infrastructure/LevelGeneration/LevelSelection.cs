using UnityEngine;

namespace LevelGeneration {
    // Какой уровень открыть: выбирается в меню до загрузки игровой сцены
    public static class LevelSelection {
        public static LevelType Type { get; private set; } = LevelType.DrawnCity;
        public static int CitySeed { get; private set; }

        // Клетка сгенерированного города
        public static Vector2Int Cell { get; private set; }

        public static void SelectDrawnCity() {
            Type = LevelType.DrawnCity;
        }

        public static void SelectCell(int citySeed, Vector2Int cell) {
            Type = LevelType.CityCell;
            CitySeed = citySeed;
            Cell = cell;
        }
    }

    public enum LevelType {
        DrawnCity,
        CityCell
    }
}
