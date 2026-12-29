using System.Collections.Generic;
using UnityEngine;

// То, что поселенец переключает в доме руками: автомат в щитке или водопроводный кран
public interface IHouseSwitch {
    string NameKey { get; }
    string StateKey { get; }

    // Клетка стены. Всё, что в одной клетке, переключают за один подход
    Vector2Int Place { get; }

    // Откуда дотянуться, лучшие места первыми
    IReadOnlyList<Vector2Int> StandingCells { get; }
    bool IsOn { get; }

    // Доходит ли до него ток или вода и пропускает ли он их дальше
    bool IsLive { get; }
    void Switch();
}
