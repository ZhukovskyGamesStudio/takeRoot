using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FlipSwitches : BTNode {
        private const float SwitchTime = 0.8f;

        private readonly Settler _settler;
        private readonly IHouseSwitchService _switches;
        private bool _isWorking;
        private float _time;

        public Action_FlipSwitches(Settler settler, IHouseSwitchService switches) {
            _settler = settler;
            _switches = switches;
        }

        public override BTNodeState Evaluate() {
            // Все автоматы и краны переключены или игрок передумал
            SwitchOrder order = _switches.GetOrderOf(_settler);
            if (order == null) {
                Stop();
                return _state = BTNodeState.Success;
            }

            if (!_isWorking) {
                _isWorking = true;
                _time = 0f;
                _settler.StartInteract(null);
            }

            _time += Time.deltaTime;
            if (_time >= SwitchTime) {
                _time = 0f;
                _switches.SwitchNext(order);
            }

            return _state = BTNodeState.Running;
        }

        public override void Reset() {
            Stop();
        }

        private void Stop() {
            if (_isWorking) {
                _isWorking = false;
                _settler.StopInteract();
            }
        }
    }
}
