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
