using System;
using System.Linq;
using GameResources;
using UnityEngine;

namespace AI.Node.Jobs {
    // Из разобранного шкафа высыпается несколько кучек. Поселенец с такой же вещью в руках подбирает соседние, а не ходит за каждой со склада
    public class Action_GatherToStore : BTNode {
        private const float Radius = 14f;

        private readonly Settler _settler;
        private readonly IResourceManager _resources;
        private readonly Func<Resource, bool> _isSuitable;
        private readonly Action_MoveToPos _move;

        public Action_GatherToStore(Settler settler, IResourceManager resources, Func<Resource, bool> isSuitable) {
            _settler = settler;
            _resources = resources;
            _isSuitable = isSuitable;
            _move = new Action_MoveToPos(settler);
        }

        public override BTNodeState Evaluate() {
            Settler_TransportToStorage data = _settler.Data.storageTransport;
            while (data.storage != null) {
                if (data.extraAmount == 0 && !TryReserveNext(data)) {
                    return _state = Leave(data);
                }

                if (!data.resource.IsAvailable) {
                    ForgetExtra(data);
                    continue;
                }

                BTNodeState moved = _move.Evaluate();
                if (moved == BTNodeState.Running) {
                    return _state = BTNodeState.Running;
                }

                if (moved == BTNodeState.Failure) {
                    data.resource.Reserved -= data.extraAmount;
                    ForgetExtra(data);
                    return _state = Leave(data);
                }

                data.resource.PickUp(data.extraAmount);
                data.amount += data.extraAmount;
                data.extraAmount = 0;
            }

            return _state = BTNodeState.Failure;
        }

        private bool TryReserveNext(Settler_TransportToStorage data) {
            int space = data.storage.GetFreeSpace(data.reservedType);
            if (space <= 0) {
                return false;
            }

            Vector3 from = _settler.transform.position;
            foreach (Resource resource in _resources.ResourcesOnGround
                         .Where(r => r.Type == data.reservedType && r.Unreserved > 0 && (r.transform.position - from).sqrMagnitude <= Radius * Radius && _isSuitable(r))
                         .OrderBy(r => (r.transform.position - from).sqrMagnitude)) {
                if (resource.GetPickUpPos(_settler.Mover) is not { } position) {
                    continue;
                }

                data.resource = resource;
                data.extraAmount = Mathf.Min(resource.Unreserved, space);
                resource.Reserved += data.extraAmount;
                data.storage.ReserveSpace(data.reservedType, data.extraAmount);
                _settler.Data.curMovePos = position;
                return true;
            }

            return false;
        }

        private static void ForgetExtra(Settler_TransportToStorage data) {
            data.storage.ReleaseSpace(data.reservedType, data.extraAmount);
            data.extraAmount = 0;
        }

        private BTNodeState Leave(Settler_TransportToStorage data) {
            if (data.storage.GetInteractPos(_settler.Mover) is not { } position) {
                return BTNodeState.Failure;
            }

            _settler.Data.curMovePos = position;
            return BTNodeState.Success;
        }
    }
}
