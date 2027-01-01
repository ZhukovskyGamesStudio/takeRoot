using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Довольный работает быстрее, замёрзший медленнее: каждая работа делит на это свою длительность
    public static class SettlerPace {
        private const float MinSpeed = 0.2f;

        public static float GetWorkTime(this Component worker, float time) {
            ISettlerSpirit mood = ServiceLocator.Container.Single<ISettlerSpirit>();
            return mood != null && worker.TryGetComponent(out AI.Settler settler) ? time / Mathf.Max(mood.GetWorkSpeed(settler), MinSpeed) : time;
        }
    }
}
