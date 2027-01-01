namespace AI.Node.Jobs {
    // Свободный поселенец сам доливает кулер, в котором кончается вода, как и заряжает динамо-машину
    public class Job_FillCooler : Selector {
        public Job_FillCooler(Settler settler) {
            SettlerData data = settler.Data;
            ConditionalAction move = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => data.targets.CoolerToFill != null && data.targets.CoolerToFill.LowWater);

            AddChild(new Sequence()
                .AddChild(new Action_FindCoolerToFill(settler))
                .AddChild(new Action_FetchWater(settler, () => data.targets.CoolerToFill))
                .AddChild(move)
                .AddChild(new Action_FillCooler(settler)));
            AddChild(new Action_ClearCoolerToFill(settler));
        }
    }
}
