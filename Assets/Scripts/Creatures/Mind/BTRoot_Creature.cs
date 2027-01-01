using AI.Node;

namespace Survival {
    // Чем раньше в списке, тем важнее. Виду достаются только те занятия, что есть в его настройках
    public class BTRoot_Creature : PrioritySelector {
        public BTRoot_Creature(CreatureMind mind) {
            CreatureConfig config = mind.Config;
            if (config.IsHeavy) {
                AddChild(new Creature_Trapped(mind));
            }

            AddChild(new Creature_Stunned(mind));
            AddChild(new Creature_Leave(mind));
            AddChild(new Creature_Flee(mind));
            if (config.Attack.IsFirst || config.Attack.FightsBack) {
                AddChild(new Creature_Strike(mind));
                AddChild(new Creature_Chase(mind));
                AddChild(new Creature_Warn(mind));
                AddChild(new Creature_CalmDown(mind));
            }

            if (config.Home.IsInHouse) {
                AddChild(new Creature_MoveIn(mind));
            }

            if (config.BaitRadius > 0f) {
                AddChild(new Creature_TakeBait(mind));
            }

            AddChild(new Creature_Investigate(mind));
            AddChild(new Creature_Watch(mind));
            AddChild(new Creature_WalkRoad(mind));
            if (config.IsSleeper) {
                AddChild(new Creature_Sleep(mind));
            }

            AddChild(new Creature_KeepUp(mind));
            AddChild(new Creature_Roam(mind));
        }
    }
}
