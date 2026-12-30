using System;

namespace AI.Node.Jobs {
    public class Jobs : Sequence {
        public Jobs(Settler settler, ICommandService commands, IResourceManager resources) {
            Selector findJob = new Selector()
                .AddChild(new Conditional(() => settler.Data.HasJob))
                .AddChild(new Action_FindJob(settler, commands))
                .AddChild(new ResetJobOnSettler(settler));
            AddChild(findJob);
            Selector jobsBehavior = new Selector() //TODO: add priority selector
                .AddChild(new Job_Search(settler))
                .AddChild(new Job_Destroy(settler))
                .AddChild(new Job_Destroy(settler, JobType.BreakDoor))
                .AddChild(new Job_Water(settler))
                .AddChild(new ResetJobOnSettler(settler));
            AddChild(jobsBehavior);
        }
        
        public static bool JobCondition(SettlerData data, JobType job) {
            return data.currTarget &&
                   data.currTarget.Data.CurrentJob == job &&
                   data.currJob == job &&
                   data.names.Race == data.currTarget.Data.RacePlacedBy;
        }
    }
}

[Flags, Serializable]
public enum JobType {
    None = 0,
    Search = 1 << 1,
    Destroy = 1 << 2,
    Water = 1 << 3,
    Transport = 1 << 4,
    Cancel = 1 << 5,
    Plant = 1 << 6,
    Explore = 1 << 7,
    BreakDoor = 1 << 8,

    // Только инструмент игрока: сам предмет получает «перенести» или «разобрать»
    Clean = 1 << 9,
}