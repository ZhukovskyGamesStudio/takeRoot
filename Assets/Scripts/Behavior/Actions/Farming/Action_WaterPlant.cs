namespace AI.Node.Jobs {
    public class Action_WaterPlant : BTNode {
        private readonly Settler _settler;

        public Action_WaterPlant(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            var plot = _settler.Data.targets.FarmingPlot;
            if (plot.PlantState != FarmingPlantState.WaitingForWater) {
                _settler.Waterer.Cancel();
                plot.Farmer = null;
                return _state = BTNodeState.Success;
            }

            if (!_settler.Waterer.HasWater(plot)) {
                _settler.Waterer.Cancel();
                plot.Farmer = null;
                return _state = BTNodeState.Failure;
            }

            _settler.Waterer.Water(plot.GetComponent<CommandTarget>());
            return _state = BTNodeState.Running;
        }
    }
}