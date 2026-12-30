namespace AI.Node.Jobs {
    public class Action_StokeBurner : BTNode {
        private readonly Settler _settler;

        public Action_StokeBurner(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Settler_Refuel data = _settler.Data.refuel;
            data.Burner.AddFuel(data.Type, data.Amount);
            data.Burner.Stoker = null;
            data.Burner = null;
            data.Source = null;
            data.IsInHands = false;
            _settler.ResourceCarrier.DropResource();
            return _state = BTNodeState.Success;
        }
    }
}
