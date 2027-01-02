using UnityEngine;

namespace LevelGeneration {
    // Крупная сетка, по которой ищут место станциям и ведут магистрали. К тому, что загружает игрок, она отношения не имеет
    public static class UtilityGrid {
        public const int Size = 150;

        public static Vector2Int GetCell(Vector2 point) => new(Mathf.FloorToInt(point.x / Size), Mathf.FloorToInt(point.y / Size));

        public static RectInt GetArea(Vector2Int cell) => new(cell * Size, Vector2Int.one * Size);
    }
}
