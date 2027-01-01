namespace AI.Node.Jobs {
    public class Action_StokeBurner : BTNode {
        private readonly Settler _settler;

        public Action_StokeBurner(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Settler_Refuel data = _settler.Data.refuel;
            data.GetBurner().AddFuel(data.Type, data.Amount);
            data.GetBurner().Stoker = null;
            data.Target = null;
            data.Source = null;
            data.IsInHands = false;
            _settler.ResourceCarrier.DropResource();
            return _state = BTNodeState.Success;
        }
    }
}
