using Survival;

namespace AI.Node.Jobs {
    // Дойти не вышло или убирать больше нечего. Всегда Failure, чтобы дерево перешло к другим делам
    public class Action_LeaveFilth : BTNode {
        private readonly Settler _settler;
        private readonly CleaningSearch _search;

        public Action_LeaveFilth(Settler settler, CleaningSearch search) {
            _settler = settler;
            _search = search;
        }

        public override BTNodeState Evaluate() {
            _search.Leave(_settler);
            return _state = BTNodeState.Failure;
        }
    }
}
