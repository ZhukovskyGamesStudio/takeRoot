namespace AI.Node.Jobs {
    // Дойти до щитка или крана и переключить то, на что указал игрок
    public class Job_FlipSwitches : Sequence {
        public Job_FlipSwitches(Settler settler, IHouseSwitchService switches) {
            ConditionalAction move = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => switches.GetOrderOf(settler) != null);

            AddChild(new Action_FindSwitchOrder(settler, switches));
            AddChild(new Selector()
                .AddChild(move)
                .AddChild(new Action_LeaveSwitchOrder(settler, switches)));
            AddChild(new Action_FlipSwitches(settler, switches));
        }
    }
}
