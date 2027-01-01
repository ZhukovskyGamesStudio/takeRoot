namespace AI.Node.Jobs {
    public class Action_ClearCoolerToFill : BTNode {
        private readonly Settler _settler;

        public Action_ClearCoolerToFill(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Cooler cooler = _settler.Data.targets.CoolerToFill;
            if (cooler != null) {
                cooler.Filler = null;
            }

            _settler.Data.targets.CoolerToFill = null;
            return _state = BTNodeState.Failure;
        }
    }
}
