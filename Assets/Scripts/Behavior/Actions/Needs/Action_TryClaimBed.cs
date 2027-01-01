using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
    public class Action_TryClaimBed : BTNode {
        private readonly Settler _settler;
        private readonly IComfortService _comfort;

        public Action_TryClaimBed(Settler settler) {
            _settler = settler;
            _comfort = ServiceLocator.Container.Single<IComfortService>();
        }

        public override BTNodeState Evaluate() {
            Bed bed = _comfort.FindBed(_settler);
            if (bed == null) {
                return _state = BTNodeState.Failure;
            }

            _comfort.ClaimBed(_settler, bed);
            return _state = BTNodeState.Success;
        }
    }
}
