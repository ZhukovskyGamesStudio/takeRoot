namespace AI.Node.Jobs {
    public class Action_FindExploreOrder : BTNode {
        private readonly Settler _settler;
        private readonly IExplorationService _exploration;

        public Action_FindExploreOrder(Settler settler, IExplorationService exploration) {
            _settler = settler;
            _exploration = exploration;
        }

        public override BTNodeState Evaluate() {
            ExploreOrder order = _exploration.TakeOrder(_settler);
            if (order == null) {
                return _state = BTNodeState.Failure;
            }

            _settler.Data.curMovePos = order.Destination;
            return _state = BTNodeState.Success;
        }

        // Поселенца отвлекли: приказ может забрать другой
        public override void Reset() {
            _exploration.LeaveOrder(_settler);
        }
    }
}
