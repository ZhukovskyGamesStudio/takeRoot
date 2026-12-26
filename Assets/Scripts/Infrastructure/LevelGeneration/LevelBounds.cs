using UnityEngine;

namespace LevelGeneration {
    // Размеры сгенерированного уровня. У нарисованного города они лежат в конфигах
    public static class LevelBounds {
        // Земля без этажей: в этих пределах ходит камера
        public static RectInt? Ground { get; private set; }

        // Земля и все этажи над ней
        public static RectInt? Map { get; private set; }

        // Выше этого на нарисованной карте ничего нет
        private static readonly RectInt DrawnGround = new(-500, -500, 1000, 1000);

        public static void SetGenerated(RectInt ground, int storeys) {
            Storeys.PlaceAbove(ground, storeys);
            Ground = ground;
            Map = new RectInt(ground.position, new Vector2Int(ground.width, ground.height + (storeys - 1) * Storeys.MapOffset));
        }

        public static void SetDrawn() {
            Storeys.PlaceAbove(DrawnGround, 1);
            Ground = null;
            Map = null;
        }
    }
}
