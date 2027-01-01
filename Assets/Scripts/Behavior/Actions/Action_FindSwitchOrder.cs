namespace AI.Node.Jobs {
    public class Action_FindSwitchOrder : BTNode {
        private readonly Settler _settler;
        private readonly IHouseSwitchService _switches;

        public Action_FindSwitchOrder(Settler settler, IHouseSwitchService switches) {
            _settler = settler;
            _switches = switches;
        }

        public override BTNodeState Evaluate() {
            SwitchOrder order = _switches.TakeOrder(_settler);
            if (order == null) {
                return _state = BTNodeState.Failure;
            }

            _settler.Data.curMovePos = order.Destination;
            return _state = BTNodeState.Success;
        }

        // Поселенца отвлекли: приказ может забрать другой
        public override void Reset() {
            _switches.LeaveOrder(_settler);
        }
    }
}
