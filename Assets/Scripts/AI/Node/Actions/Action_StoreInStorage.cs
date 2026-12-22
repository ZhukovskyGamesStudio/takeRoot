namespace AI.Node.Jobs {
    public class Action_StoreInStorage : BTNode {
        private readonly Settler _settler;

        public Action_StoreInStorage(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Settler_TransportToStorage data = _settler.Data.storageTransport;
            data.storage.Store(data.reservedType, data.amount);
            _settler.ResourceCarrier.DropResource();
            _settler.Data.storageTransport = new Settler_TransportToStorage();
            return _state = BTNodeState.Success;
        }
    }
}
