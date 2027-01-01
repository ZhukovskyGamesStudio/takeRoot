using UnityEngine;

namespace Survival {
    public interface ILeisurePlace {
        Vector2Int Cell { get; }
        // Кому это в радость: телевизор роботам, патефон растениям
        RaceFlags Races { get; }
        // Включено и есть ток
        bool IsWorking { get; }
        // На сколько клеток слышно или видно
        float Radius { get; }
        // Русский ключ мысли и её вклад, например «слушает музыку» +6
        string ThoughtKey { get; }
        float ThoughtValue { get; }
    }
}
