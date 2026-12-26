namespace AI.Node.Jobs {
    // Дойти до клетки, которую игрок отметил инструментом «исследовать»
    public class Job_Explore : Sequence {
        public Job_Explore(Settler settler, IExplorationService exploration) {
            ConditionalAction move = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => exploration.GetOrderOf(settler) != null);

            AddChild(new Action_FindExploreOrder(settler, exploration));
            AddChild(new Selector()
                .AddChild(move)
                .AddChild(new Action_LeaveExploreOrder(settler, exploration)));
            AddChild(new Action_FinishExploreOrder(settler, exploration));
        }
    }
}
