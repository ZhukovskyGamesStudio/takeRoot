using System.Collections.Generic;

namespace Survival {
    // Что у одного поселенца на душе
    public class SettlerMind {
        public readonly AI.Settler Settler;
        public readonly List<Thought> Thoughts = new();
        public readonly Dictionary<string, Thought> Memories = new();

        // Из чего сложилась скорость. Заполнено только у второго игрока, хост считает её сам
        public readonly List<SpeedReason> SpeedReasons = new();

        public float Mood;
        public bool IsNew = true;
        public float? StepTime;
        public float LastUpdate, NextUpdate;

        // Игровых часов подряд в самом плохом или хорошем настроении
        public float BrokenHours, HappyHours;

        // Сколько ещё длится срыв или вдохновение и когда можно снова
        public float ConditionHours, PauseHours, BreakdownPauseHours;

        public SettlerMind(AI.Settler settler) {
            Settler = settler;
        }
    }
}
