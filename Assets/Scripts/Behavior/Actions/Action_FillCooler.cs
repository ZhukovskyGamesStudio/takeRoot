namespace AI.Node.Jobs {
    public class Action_FillCooler : BTNode {
        private readonly Settler _settler;

        public Action_FillCooler(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Cooler cooler = _settler.Data.targets.CoolerToFill;
            // Кулер могли сломать, пока его доливали
            if (cooler == null) {
                _settler.Waterer.Cancel();
                return _state = BTNodeState.Failure;
            }

            if (cooler.HighWater) {
                _settler.Waterer.Cancel();
                cooler.Filler = null;
                _settler.Data.targets.CoolerToFill = null;
                return _state = BTNodeState.Success;
            }

            if (!_settler.Waterer.HasWater(cooler)) {
                _settler.Waterer.Cancel();
                return _state = BTNodeState.Failure;
            }

            _settler.Waterer.Water(cooler.CommandTarget);
            return _state = BTNodeState.Running;
        }
    }
}
