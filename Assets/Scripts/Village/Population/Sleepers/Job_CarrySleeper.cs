using AI;
using AI.Node;
using UnityEngine;

namespace Survival {
    // Сходить за спящим, взять на руки и положить на стенд
    public class Job_CarrySleeper : BTNode {
        private readonly AI.Settler _settler;
        private readonly ISleeperService _sleepers;
        private Sleeper _sleeper;
        private bool _isCarrying;

        public Job_CarrySleeper(AI.Settler settler, ISleeperService sleepers) {
            _settler = settler;
            _sleepers = sleepers;
        }

        public override BTNodeState Evaluate() {
            if (_sleeper == null) {
                _sleeper = _sleepers?.FindWanted(_settler);
                _isCarrying = false;
                if (_sleeper == null) {
                    return _state = BTNodeState.Failure;
                }

                _sleeper.CarryBy = _settler;
            }

            // Стенд снесли или приказ отменили
            if (_sleeper.Target == null || !TryGetPlace(out Vector3 place)) {
                Reset();
                return _state = BTNodeState.Failure;
            }

            if (!_settler.Mover.IsAtPosition(place)) {
                _settler.Mover.MoveTo(place);
                return _state = BTNodeState.Running;
            }

            if (!_isCarrying) {
                _isCarrying = true;
                _sleeper.PickUp(_settler);
                return _state = BTNodeState.Running;
            }

            _sleeper.Target.Put(_sleeper);
            _sleeper = null;
            return _state = BTNodeState.Success;
        }

        public override void Reset() {
            if (_sleeper != null) {
                if (_isCarrying) {
                    _sleeper.Drop();
                }

                _sleeper.CarryBy = null;
            }

            _sleeper = null;
            _isCarrying = false;
        }

        private bool TryGetPlace(out Vector3 place) {
            Vector3? found = _isCarrying ? _sleeper.Target.GetPlaceNear(_settler.Mover) : _sleeper.transform.position;
            place = found ?? default;
            return found != null && _settler.Mover.HasPath(place);
        }
    }
}
