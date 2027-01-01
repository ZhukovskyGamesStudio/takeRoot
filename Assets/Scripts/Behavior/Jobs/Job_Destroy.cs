using System;

namespace AI.Node.Jobs {
    public class Job_Destroy : Sequence {
        public Job_Destroy(Settler settler, JobType job = JobType.Destroy) {
            SettlerData data = settler.Data;
            Func<bool> condition = () => Jobs.JobCondition(data, job);
            ConditionalAction move = new ConditionalAction().Do(new Action_MoveTo(settler)).While(condition);
            ConditionalAction hit = new ConditionalAction().Do(new Action_Hit(settler)).While(condition);

            AddChild(move);
            AddChild(hit);
        }
    }
}