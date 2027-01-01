using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Грязь на полах. Это не предмет: её нельзя поднять, можно только убрать. На улице пачкать нечего
    public interface IFilthService : IService {
        // 1 — ни пятнышка. На улице всегда 1
        float GetCleanliness(Room room);

        // 0 — чисто, 3 — грязнее некуда
        int GetLevel(Vector2Int cell);

        // Чей приказ убрать клетку. None — никто не приказывал
        Race GetOrder(Vector2Int cell);
        IReadOnlyCollection<Vector2Int> Ordered { get; }

        // Игрок: приказать или отменить на всём прямоугольнике клеток, показать под курсором, что возьмёт инструмент
        void Order(RectInt area, bool isOrdered);
        void ShowHint(RectInt? area);

        // Хост. Кто-то ступил на клетку: с улицы земля попадает на ноги, а с ног на пол
        void Walk(FilthFeet feet, Vector2Int cell, FilthKind kind = FilthKind.Dirt, float untidiness = 1f);

        // Хост. Вещь сломали: вокруг мусор
        void AddLitter(IEnumerable<Vector2Int> cells);

        // Хост. Убрать одну ступень
        void Clean(Vector2Int cell);
    }
}
