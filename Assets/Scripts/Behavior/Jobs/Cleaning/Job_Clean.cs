using Survival;

namespace AI.Node.Jobs {
    // Дойти до грязной клетки и убрать её. isOrdered — по приказу игрока, иначе сам у себя дома
    public class Job_Clean : Sequence {
        public Job_Clean(Settler settler, CleaningSearch search, IFilthService filth, float cleanTime, bool isOrdered) {
            ConditionalAction move = new ConditionalAction().Do(new Action_MoveToPos(settler)).While(() => search.IsActual(settler));
            AddChild(new Action_FindFilth(settler, search, isOrdered));
            AddChild(new Selector()
                .AddChild(move)
                .AddChild(new Action_LeaveFilth(settler, search)));
            AddChild(new Action_CleanFilth(settler, search, filth, cleanTime));
        }
    }
}
