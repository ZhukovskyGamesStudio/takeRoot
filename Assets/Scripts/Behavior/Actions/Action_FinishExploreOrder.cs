namespace AI.Node.Jobs {
    public class Action_FinishExploreOrder : BTNode {
        private readonly Settler _settler;
        private readonly IExplorationService _exploration;

        public Action_FinishExploreOrder(Settler settler, IExplorationService exploration) {
            _settler = settler;
            _exploration = exploration;
        }

        public override BTNodeState Evaluate() {
            _exploration.FinishOrder(_settler);
            return _state = BTNodeState.Success;
        }
    }
}
