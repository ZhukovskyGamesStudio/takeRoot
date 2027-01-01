using UnityEngine;

namespace Survival {
    // Постройка, которая берёт ток из дома. Чем их больше, тем быстрее генератор съедает топливо
    public interface IPowerConsumer {
        Vector2Int Cell { get; }

        // Сколько тока берёт прямо сейчас: лампа или вентилятор — 1
        float Load { get; }
    }
}
