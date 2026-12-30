using System;
using UnityEngine;

namespace Survival {
    // Опасное место стартовой клетки: медведь, занявший магазин
    public interface IDenService : IService {
        // null, если берлоги на этой карте нет
        Room Den { get; }
        bool IsCleared { get; }
        event Action Cleared;

        // Где стоит метка логова: перед входом
        Vector2 MarkPosition { get; }

        // 0…100: насколько медведь держится за берлогу. На нуле уходит насовсем
        float Attachment { get; }

        // Русский ключ: «Спит», «Бродит» и так далее. Пусто, если медведя нет
        string StateText { get; }
        Vector2 BearPosition { get; }
    }
}
