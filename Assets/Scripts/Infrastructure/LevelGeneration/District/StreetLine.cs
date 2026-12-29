using UnityEngine;

namespace LevelGeneration {
    // Провод или труба на улице, концы — там, где они нарисованы на экране
    public class StreetLine {
        public Vector2 From, To;
        public float Sag;

        // На какой высоте над землёй концы
        public float FromHeight, ToHeight;

        // Опоры, к которым провод привязан
        public FurniturePlan FromPole, ToPole;

        // До какой доли длины линия нарисована: дальше кончается карта
        public float Part;

        // Чей это ввод. Пусто у того, что идёт вдоль улицы
        public PlacedHouse House;
        public bool IsUnderground;

        // Провод прикреплён к фасаду не над счётчиком, и дальше кабель идёт по стене досюда
        public Vector2? Meter;

        // Точка на земле под проводом
        public Vector2 GetGround(float part) => Vector2.Lerp(From + Vector2.down * FromHeight, To + Vector2.down * ToHeight, part);

        public Vector2 GetPoint(float part) => Vector2.Lerp(From, To, part) + Vector2.down * (4f * Sag * part * (1f - part));
    }
}
