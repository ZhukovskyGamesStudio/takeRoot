using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    // Топка, в которой кончается топливо, и ближайшее, чем её накормить
    public class Action_FindBurner : BTNode {
        // Путь ищется к каждому складу, каждый тик это дорого
        private const float SearchInterval = 1.5f;

        private readonly Settler _settler;
        private readonly IResourceManager _resources;
        private float _nextSearchTime;

        public Action_FindBurner(Settler settler, IResourceManager resources) {
            _settler = settler;
            _resources = resources;
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextSearchTime) {
                return _state = BTNodeState.Failure;
            }

            _nextSearchTime = Time.time + SearchInterval;
            foreach (Burner burner in ActiveObjects<Burner>.All) {
                if (burner.NeedsFuel && burner.GetReachablePos(_settler.Mover) != null && TryReserve(burner)) {
                    return _state = BTNodeState.Success;
                }
            }

            return _state = BTNodeState.Failure;
        }

        private bool TryReserve(Burner burner) {
            foreach (ResourceType type in burner.Fuels) {
                IResourceSource source = _resources.FindReachableResource(type, _settler.Mover, burner.GetMissingAmount(type));
                int amount = source == null ? 0 : Mathf.Min(burner.GetMissingAmount(type), source.Amount - source.Reserved);
                if (amount <= 0 || source.GetPickUpPos(_settler.Mover) is not { } position) {
                    continue;
                }

                source.Reserved += amount;
                burner.Stoker = _settler;
                Settler_Refuel data = _settler.Data.refuel;
                data.Burner = burner;
                data.Source = source;
                data.Type = type;
                data.Amount = amount;
                _settler.Data.curMovePos = position;
                return true;
            }

            return false;
        }
    }
}
