using System.Collections.Generic;
using UnityEngine;

// То, что поселенец переключает руками: автомат в щитке, водопроводный кран или задвижка на улице
public interface IHouseSwitch {
    string NameKey { get; }
    string StateKey { get; }

    // Номер квартиры или магазина в названии, 0 — его там нет
    int Number { get; }

    // Клетка стены. Всё, что в одной клетке, переключают за один подход
    Vector2Int Place { get; }

    // Откуда дотянуться, лучшие места первыми
    IReadOnlyList<Vector2Int> StandingCells { get; }
    bool IsOn { get; }

    // Доходит ли до него ток или вода и пропускает ли он их дальше
    bool IsLive { get; }
    void Switch();
}
