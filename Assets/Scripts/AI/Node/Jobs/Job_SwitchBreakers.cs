namespace AI.Node.Jobs {
    // Дойти до щитка и переключить автоматы, на которые указал игрок
    public class Job_SwitchBreakers : Sequence {
        public Job_SwitchBreakers(Settler settler, IHousePowerService power) {
            ConditionalAction move = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => power.GetOrderOf(settler) != null);

            AddChild(new Action_FindPanelOrder(settler, power));
            AddChild(new Selector()
                .AddChild(move)
                .AddChild(new Action_LeavePanelOrder(settler, power)));
            AddChild(new Action_SwitchBreakers(settler, power));
        }
    }
}
