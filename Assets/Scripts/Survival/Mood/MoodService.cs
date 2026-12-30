using System.Collections.Generic;

namespace Survival {
    // Каркас: настроение у всех ровное
    public class MoodService : IMoodService {
        private readonly List<IThoughtSource> _sources = new();
        private readonly List<Thought> _none = new();

        public float GetMood(AI.Settler settler) => 60f;
        public IReadOnlyList<Thought> GetThoughts(AI.Settler settler) => _none;

        public void AddSource(IThoughtSource source) {
            _sources.Add(source);
        }

        public void Remember(AI.Settler settler, string key, float value, float hours) {
        }

        public float GetWorkSpeed(AI.Settler settler) => 1f;
    }
}
