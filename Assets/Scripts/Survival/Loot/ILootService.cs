using UnityEngine;

namespace Survival {
    public interface ILootService : IService {
        // Обыскать можно один раз, разобрать — тоже
        bool CanSearch(GridObject target);

        // Высыпает найденное рядом с обысканным предметом
        void Search(GridObject target, AI.Settler settler);

        // Что даст разборка: материалы зависят от мебели
        void Dismantle(GridObject target, AI.Settler settler);

        // Добавить добычу в случайные ёмкости комнаты, например богатства берлоги
        void Enrich(Room room, ResourceType type, int amount);
    }
}
