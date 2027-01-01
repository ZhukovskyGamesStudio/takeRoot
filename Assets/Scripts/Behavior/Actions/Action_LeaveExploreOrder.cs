namespace AI.Node.Jobs {
    // Дойти не вышло. Всегда Failure, чтобы дерево перешло к другим делам
    public class Action_LeaveExploreOrder : BTNode {
        private readonly Settler _settler;
        private readonly IExplorationService _exploration;

        public Action_LeaveExploreOrder(Settler settler, IExplorationService exploration) {
            _settler = settler;
            _exploration = exploration;
        }

        public override BTNodeState Evaluate() {
            _exploration.LeaveOrder(_settler);
            return _state = BTNodeState.Failure;
        }
    }
}
