namespace AI.Node.Jobs {
    // Дойти не вышло. Всегда Failure, чтобы дерево перешло к другим делам
    public class Action_LeavePanelOrder : BTNode {
        private readonly Settler _settler;
        private readonly IHousePowerService _power;

        public Action_LeavePanelOrder(Settler settler, IHousePowerService power) {
            _settler = settler;
            _power = power;
        }

        public override BTNodeState Evaluate() {
            _power.LeaveOrder(_settler);
            return _state = BTNodeState.Failure;
        }
    }
}
