using UnityEngine;

// Поселенец глазами мира: туману и климату важно только, где он и какой расы
public interface IInhabitant {
    Race Race { get; }
    bool IsDead { get; }
    Vector2Int PosOnGrid { get; }

    // Где нарисован: на лестнице это не его клетка
    Vector2 Position { get; }
}
