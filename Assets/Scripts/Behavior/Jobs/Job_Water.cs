using System;

namespace AI.Node.Jobs {
    public class Job_Water : Sequence {
        public Job_Water(Settler settler) {
            SettlerData data = settler.Data;
            Func<bool> condition = () => Jobs.JobCondition(data, JobType.Water);
            ConditionalAction move = new ConditionalAction().Do(new Action_MoveTo(settler)).While(condition);
            ConditionalAction water = new ConditionalAction().Do(new Action_Water(settler)).While(condition);

            // Не нашлось где набрать — приказ снимет сам полив
            AddChild(new Selector().AddChild(new Action_FetchWater(settler, () => data.currTarget)).AddChild(new Conditional(() => true)));
            AddChild(move);
            AddChild(water);
        }
    }
}