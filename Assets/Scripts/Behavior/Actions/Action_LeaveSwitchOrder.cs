namespace AI.Node.Jobs {
    // Дойти не вышло. Всегда Failure, чтобы дерево перешло к другим делам
    public class Action_LeaveSwitchOrder : BTNode {
        private readonly Settler _settler;
        private readonly IHouseSwitchService _switches;

        public Action_LeaveSwitchOrder(Settler settler, IHouseSwitchService switches) {
            _settler = settler;
            _switches = switches;
        }

        public override BTNodeState Evaluate() {
            _switches.LeaveOrder(_settler);
            return _state = BTNodeState.Failure;
        }
    }
}
