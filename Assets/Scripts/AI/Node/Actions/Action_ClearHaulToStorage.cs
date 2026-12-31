namespace AI.Node.Jobs {
    public class Action_ClearHaulToStorage : BTNode {
        private readonly Settler _settler;
        private readonly IResourceManager _resources;

        public Action_ClearHaulToStorage(Settler settler, IResourceManager resources) {
            _settler = settler;
            _resources = resources;
        }

        public override BTNodeState Evaluate() {
            Settler_TransportToStorage data = _settler.Data.storageTransport;
            if (data.amount > 0) {
                if (data.storage != null) {
                    data.storage.ReleaseSpace(data.reservedType, data.amount);
                }

                if (data.isInHands) {
                    _resources.SpawnResource((UnityEngine.Vector2)_settler.Mover.Cell, data.reservedType, data.amount);
                    _settler.ResourceCarrier.DropResource();
                } else if (data.resource != null) {
                    data.resource.Reserved -= data.amount;
                }
            }

            if (data.extraAmount > 0) {
                if (data.storage != null) {
                    data.storage.ReleaseSpace(data.reservedType, data.extraAmount);
                }

                if (data.resource != null) {
                    data.resource.Reserved -= data.extraAmount;
                }
            }

            _settler.Data.storageTransport = new Settler_TransportToStorage();
            return _state = BTNodeState.Failure;
        }
    }
}
