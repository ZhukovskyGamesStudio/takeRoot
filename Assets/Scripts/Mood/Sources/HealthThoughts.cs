using System.Collections.Generic;

namespace Survival {
    // Что чувствует тот, кому место уже навредило
    public class HealthThoughts : IThoughtSource {
        private readonly IHealthService _health;
        private readonly MoodConfig _config;

        public HealthThoughts(IHealthService health, MoodConfig config) {
            _health = health;
            _config = config;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            bool isPlant = settler.Race == Race.Plants;
            Add(settler, thoughts, Harm.Cold, isPlant ? "холод до корней" : "застыла смазка", isPlant ? "вянет от холода" : "батарея замерзает");
            Add(settler, thoughts, Harm.Heat, isPlant ? "листья повисли от жары" : "горячий корпус", isPlant ? "засыхает" : "плавится изоляция");
            Add(settler, thoughts, Harm.Rust, "скрипят суставы", "ржавчина разъедает");
        }

        private void Add(AI.Settler settler, List<Thought> thoughts, Harm harm, string warning, string severe) {
            float exposure = _health.GetExposure(settler, harm);
            if (exposure >= _config.Severe) {
                thoughts.Add(new Thought(severe, -14f));
            } else if (exposure >= _config.Warning) {
                thoughts.Add(new Thought(warning, -5f));
            }
        }
    }
}
