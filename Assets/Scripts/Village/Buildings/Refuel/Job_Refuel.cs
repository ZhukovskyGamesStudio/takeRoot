namespace AI.Node.Jobs {
    // Подбросить в печку или генератор, пока огонь не погас
    public class Job_Refuel : Selector {
        public Job_Refuel(Settler settler, IResourceManager resources) {
            Settler_Refuel data = settler.Data.refuel;
            ConditionalAction moveToFuel = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => data.GetBurner() != null && data.Source is { IsAvailable: true });
            ConditionalAction moveToBurner = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => data.GetBurner() != null);

            AddChild(new Sequence()
                .AddChild(new Action_FindBurner(settler, resources))
                .AddChild(moveToFuel)
                .AddChild(new Action_PickUpFuel(settler))
                .AddChild(moveToBurner)
                .AddChild(new Action_StokeBurner(settler)));
            AddChild(new Action_ClearRefuel(settler, resources));
        }
    }
}
