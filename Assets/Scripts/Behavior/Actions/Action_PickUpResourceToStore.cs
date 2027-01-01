using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_PickUpResourceToStore : BTNode {
        private readonly Settler _settler;

        public Action_PickUpResourceToStore(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Settler_TransportToStorage data = _settler.Data.storageTransport;
            Vector3? storagePos = data.storage.GetInteractPos(_settler.Mover);
            if (storagePos == null) {
                return _state = BTNodeState.Failure;
            }

            data.resource.PickUp(data.amount);
            data.isInHands = true;
            _settler.ResourceCarrier.CarryResource(data.reservedType);
            _settler.Data.curMovePos = storagePos.Value;
            return _state = BTNodeState.Success;
        }
    }
}
