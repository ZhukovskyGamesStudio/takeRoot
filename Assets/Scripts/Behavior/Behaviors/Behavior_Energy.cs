using AI.Node;
using AI.Node.Jobs;
using Survival;

namespace AI.Behaviors {
    // Сон: в своей постели, а если её нет — на земле, но в самом сносном месте поблизости
    public class Behavior_Energy : Sequence {
        public Behavior_Energy(Settler settler, IComfortService comfort) {
            SettlerData data = settler.Data;
            AddChild(new Conditional(() => comfort.WantsToSleep(settler) || data.needs.Value.Energy.isSleeping));

            Sequence sleepOnBed = new Sequence()
                .AddChild(new Selector().AddChild(new Conditional(() => data.targets.Bed != null)).AddChild(new Action_TryClaimBed(settler)))
                .AddChild(new Action_GetFreePosNearBed(settler))
                .AddChild(new ConditionalAction().Do(new Action_MoveToPos(settler)).While(() => data.targets.Bed != null))
                .AddChild(new Action_Sleep(settler));

            // Днём без постели поселенец терпит до последнего, а ночью ложится как есть
            Sequence sleepOnGround = new Sequence()
                .AddChild(new Conditional(() => data.needs.Value.Energy.IsCriticalTired || comfort.IsBedtime(settler)))
                .AddChild(new Action_PickSleepingSpot(settler, comfort))
                .AddChild(new Selector().AddChild(new Action_MoveToPos(settler)).AddChild(new Conditional(() => true)))
                .AddChild(new Action_SleepOnGround(settler));

            AddChild(new Selector().AddChild(sleepOnBed).AddChild(sleepOnGround));
        }
    }
}
