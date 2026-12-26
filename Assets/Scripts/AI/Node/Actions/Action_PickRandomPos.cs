using CodeBase.Services;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_PickRandomPos : BTNode {
        private readonly Settler _settler;
        private readonly IGridService _grid;
        private int _range = 1;

        public Action_PickRandomPos(Settler settler) {
            _settler = settler;
            _grid = ServiceLocator.Container.Single<IGridService>();
        }

        public override BTNodeState Evaluate() {
            _settler.Data.IdleMoveTimer += Time.deltaTime * Random.Range(0.7f,1.3f);
            if (_settler.Data.IdleMoveTimer < _settler.Data.IdleMoveCooldown) {
                return BTNodeState.Failure;
            }
            Vector3 offset = new(Random.Range(-_range, _range + 1), Random.Range(-_range, _range + 1));
            Vector3 pos = _settler.transform.position + offset;
            if (!_grid.IsPlannedPos(pos) && _settler.Mover.HasPath(pos)) {
                _settler.Data.curMovePos = pos;
                _settler.Data.HasMovePos = true;
                _settler.Data.IsIdle = true;
                return _state = BTNodeState.Success;
            }
            return _state = BTNodeState.Failure;
        }
    }
}