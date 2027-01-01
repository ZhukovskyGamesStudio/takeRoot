using System.Collections.Generic;

namespace Survival {
    // Предметы под текстом: «Стоимость», «Где делают». Каждый ведёт на свою страницу
    public class GuideGroup {
        public string Title;
        public readonly List<GuideItem> Items = new();
    }
}
