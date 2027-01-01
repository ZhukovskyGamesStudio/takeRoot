using UnityEngine;

namespace AI.Node.Jobs {
    // Вещь, которая лежит не в том ящике: её там больше не хранят, или есть ящик важнее
    public class Action_FindMisplacedResource : BTNode {
        // Спешить некуда, а перебирать все ящики дорого
        private const float SearchCooldown = 2f;

        private readonly Settler _settler;
        private readonly IStorageService _storages;

        private float _nextSearchTime;

        public Action_FindMisplacedResource(Settler settler, IStorageService storages) {
            _settler = settler;
            _storages = storages;
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextSearchTime) {
                return _state = BTNodeState.Failure;
            }

            if (_storages.TryFindMisplaced(_settler.Mover, _settler.transform.position, out StoredResource resource, out Storage target) && resource.GetPickUpPos(_settler.Mover) is { } position) {
                _settler.Data.storageTransport.Reserve(resource, target);
                _settler.Data.curMovePos = position;
                return _state = BTNodeState.Success;
            }

            _nextSearchTime = Time.time + SearchCooldown;
            return _state = BTNodeState.Failure;
        }

        public override void Reset() {
            _nextSearchTime = 0f;
        }
    }
}
