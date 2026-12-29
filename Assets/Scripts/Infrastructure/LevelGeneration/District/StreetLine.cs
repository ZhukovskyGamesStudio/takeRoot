using UnityEngine;

namespace LevelGeneration {
    // Провод или труба на улице, концы — там, где они нарисованы на экране
    public class StreetLine {
        public Vector2 From, To;
        public float Sag;

        // До какой доли длины линия нарисована: дальше кончается карта
        public float Part;

        // Чей это ввод. Пусто у того, что идёт вдоль улицы
        public PlacedHouse House;
        public bool IsUnderground;

        public Vector2 GetPoint(float part) => Vector2.Lerp(From, To, part) + Vector2.down * (4f * Sag * part * (1f - part));
    }
}
