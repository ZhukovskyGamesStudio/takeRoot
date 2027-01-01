using UnityEngine;

namespace AI.Node.Jobs {
    // Несёт вещь к ящику. Если по дороге её там запретили хранить, сворачивает к другому, а не нашлось другого — кладёт куда нёс: бросать на пол хуже
    public class Action_CarryToStorage : BTNode {
        private const float SearchCooldown = 2f;

        private readonly Settler _settler;
        private readonly IStorageService _storages;
        private readonly Action_MoveToPos _move;

        private float _nextSearchTime;

        public Action_CarryToStorage(Settler settler, IStorageService storages) {
            _settler = settler;
            _storages = storages;
            _move = new Action_MoveToPos(settler);
        }

        public override BTNodeState Evaluate() {
            Settler_TransportToStorage data = _settler.Data.storageTransport;
            if (data.storage == null) {
                return _state = BTNodeState.Failure;
            }

            if (!data.storage.Accepts(data.reservedType) && Time.time >= _nextSearchTime) {
                _nextSearchTime = Time.time + SearchCooldown;
                TryRedirect(data);
            }

            return _state = _move.Evaluate();
        }

        // Часть может не поместиться, поэтому другой ящик годится, только если войдёт всё
        private void TryRedirect(Settler_TransportToStorage data) {
            Storage other = _storages.FindStorageFor(data.reservedType, _settler.Mover, _settler.transform.position);
            if (other == null || other.GetFreeSpace(data.reservedType) < data.amount || other.GetInteractPos(_settler.Mover) is not { } position) {
                return;
            }

            data.storage.ReleaseSpace(data.reservedType, data.amount);
            other.ReserveSpace(data.reservedType, data.amount);
            data.storage = other;
            _settler.Data.curMovePos = position;
        }
    }
}
