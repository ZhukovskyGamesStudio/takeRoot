using AI.Node;
using AI.Node.Jobs;

namespace AI.Behaviors {
    // Голод, холод и запущенность отнимают здоровье постепенно, это считает HealthService. Здесь только развязка
    public class Behavior_Death : Sequence {
        public Behavior_Death(Settler settler) {
            AddChild(new Conditional(() => !Settler.Immortal));
            AddChild(new Conditional(() => settler.Data.needs.Value.Hp <= 0f));
            AddChild(new Action_Die(settler, DeathCause.Hp));
        }
    }
}
