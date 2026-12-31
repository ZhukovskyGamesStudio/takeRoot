using System;
using System.Linq;
using GameResources;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FindResourceToStore : BTNode {
        private const float SEARCH_COOLDOWN = 0.5f;

        private readonly Settler _settler;
        private readonly IResourceManager _resources;
        private readonly IStorageService _storages;
        private readonly Func<Resource, bool> _isSuitable;

        private float _nextSearchTime;

        public Action_FindResourceToStore(Settler settler, IResourceManager resources, IStorageService storages, Func<Resource, bool> isSuitable) {
            _settler = settler;
            _resources = resources;
            _storages = storages;
            _isSuitable = isSuitable;
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextSearchTime) {
                return _state = BTNodeState.Failure;
            }

            Vector3 settlerPos = _settler.transform.position;
            foreach (Resource resource in _resources.ResourcesOnGround
                         .Where(r => r.Unreserved > 0 && _isSuitable(r))
                         .OrderBy(r => Storeys.GetWalkDistance(settlerPos, r.transform.position))) {
                Storage storage = _storages.FindStorageFor(resource.Type, _settler.Mover, resource.transform.position);
                Vector3? pickUpPos = storage != null ? resource.GetPickUpPos(_settler.Mover) : null;
                if (pickUpPos == null) {
                    continue;
                }

                Reserve(resource, storage);
                _settler.Data.curMovePos = pickUpPos.Value;
                return _state = BTNodeState.Success;
            }

            _nextSearchTime = Time.time + SEARCH_COOLDOWN;
            return _state = BTNodeState.Failure;
        }

        public override void Reset() {
            _nextSearchTime = 0;
        }

        private void Reserve(Resource resource, Storage storage) {
            Settler_TransportToStorage data = _settler.Data.storageTransport;
            data.resource = resource;
            data.storage = storage;
            data.reservedType = resource.Type;
            data.amount = Mathf.Min(resource.Unreserved, storage.GetFreeSpace(resource.Type));
            data.isInHands = false;
            resource.Reserved += data.amount;
            storage.ReserveSpace(data.reservedType, data.amount);
        }
    }
}
