namespace AI.Node.Jobs {
    // Топливо из рук остаётся на полу, топка снова ждёт кочегара
    public class Action_ClearRefuel : BTNode {
        private readonly Settler _settler;
        private readonly IResourceManager _resources;

        public Action_ClearRefuel(Settler settler, IResourceManager resources) {
            _settler = settler;
            _resources = resources;
        }

        public override BTNodeState Evaluate() {
            Settler_Refuel data = _settler.Data.refuel;
            if (data.GetBurner() != null && data.GetBurner().Stoker == _settler) {
                data.GetBurner().Stoker = null;
            }

            if (data.IsInHands) {
                _resources.SpawnResource((UnityEngine.Vector2)_settler.Mover.Cell, data.Type, data.Amount);
                _settler.ResourceCarrier.DropResource();
            } else if (data.Source != null) {
                data.Source.Reserved -= data.Amount;
            }

            data.Target = null;
            data.Source = null;
            data.IsInHands = false;
            return _state = BTNodeState.Failure;
        }
    }
}
