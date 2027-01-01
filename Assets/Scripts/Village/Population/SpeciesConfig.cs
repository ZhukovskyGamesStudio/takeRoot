using System;
using UnityEngine;

namespace Survival {
    [Serializable]
    public class SpeciesConfig {
        public Subrace Subrace;
        public GameObject Prefab;

        // Как он лежит, пока не проснулся
        public Sprite SleepingSprite;

        // Лицо в панелях
        public Sprite Portrait;

        // Растение можно вырастить из семени, робота — собрать из деталей. Остальных только находят
        public bool CanCreate;
        public Race Race => Subrace is Subrace.Chamomile or Subrace.Succulent ? Race.Plants : Race.Robots;
    }
}
