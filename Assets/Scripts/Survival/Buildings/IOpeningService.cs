using UnityEngine;

namespace Survival {
    // Проёмы и окна домов: где их можно занавесить и что уже занавешено
    public interface IOpeningService : IService {
        // Окно или проём без целой двери под клеткой либо рядом с ней
        bool TryFind(Vector2Int cell, bool isWindow, out RectInt area);
        bool IsCovered(RectInt area);
        void Cover(RectInt area, float insulation);
        void Uncover(RectInt area);
    }
}
