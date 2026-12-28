namespace AI.Node.Jobs {
    public class Action_FindPanelOrder : BTNode {
        private readonly Settler _settler;
        private readonly IHousePowerService _power;

        public Action_FindPanelOrder(Settler settler, IHousePowerService power) {
            _settler = settler;
            _power = power;
        }

        public override BTNodeState Evaluate() {
            PanelOrder order = _power.TakeOrder(_settler);
            if (order == null) {
                return _state = BTNodeState.Failure;
            }

            _settler.Data.curMovePos = order.Destination;
            return _state = BTNodeState.Success;
        }

        // Поселенца отвлекли: приказ может забрать другой
        public override void Reset() {
            _power.LeaveOrder(_settler);
        }
    }
}
