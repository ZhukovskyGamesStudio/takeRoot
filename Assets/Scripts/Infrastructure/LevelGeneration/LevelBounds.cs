using UnityEngine;

namespace LevelGeneration {
    // Размеры сгенерированного уровня. У нарисованного города они лежат в конфигах
    public static class LevelBounds {
        // Земля без этажей: в этих пределах ходит камера
        public static RectInt? Ground { get; private set; }

        // Земля, все этажи над ней и полоса подвалов под ней
        public static RectInt? Map { get; private set; }

        // Выше этого на нарисованной карте ничего нет
        private static readonly RectInt DrawnGround = new(-500, -500, 1000, 1000);

        public static void SetGenerated(RectInt ground, int storeys, bool hasBasements) {
            Storeys.Place(ground, storeys, hasBasements);
            Ground = ground;
            int below = hasBasements ? Storeys.MapOffset : 0;
            Map = new RectInt(ground.x, ground.y - below, ground.width, below + ground.height + (storeys - 1) * Storeys.MapOffset);
        }

        public static void SetDrawn() {
            Storeys.Place(DrawnGround, 1, false);
            Ground = null;
            Map = null;
        }
    }
}
