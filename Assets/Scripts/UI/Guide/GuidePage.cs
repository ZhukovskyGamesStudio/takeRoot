using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Страница справочника, уже на языке игрока
    public class GuidePage {
        public string Id;
        public string Title;
        public GuideSection Section;
        public string Text = string.Empty;
        public readonly List<Sprite> Pictures = new();
        public readonly List<GuideGroup> Groups = new();

        // Что в игре открывает эту страницу: имена спрайтов и компонентов
        public readonly List<string> Keys = new();
    }
}
