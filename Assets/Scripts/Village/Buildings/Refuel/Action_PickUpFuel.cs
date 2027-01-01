using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_PickUpFuel : BTNode {
        private readonly Settler _settler;

        public Action_PickUpFuel(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            Settler_Refuel data = _settler.Data.refuel;
            if (data.GetBurner().GetReachablePos(_settler.Mover) is not { } position) {
                return _state = BTNodeState.Failure;
            }

            data.Source.PickUp(data.Amount);
            data.IsInHands = true;
            _settler.ResourceCarrier.CarryResource(data.Type);
            _settler.Data.curMovePos = position;
            return _state = BTNodeState.Success;
        }
    }
}
