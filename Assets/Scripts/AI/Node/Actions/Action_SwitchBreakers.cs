using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_SwitchBreakers : BTNode {
        private const float SwitchTime = 0.8f;

        private readonly Settler _settler;
        private readonly IHousePowerService _power;
        private bool _isWorking;
        private float _time;

        public Action_SwitchBreakers(Settler settler, IHousePowerService power) {
            _settler = settler;
            _power = power;
        }

        public override BTNodeState Evaluate() {
            // Все автоматы переключены или игрок передумал
            PanelOrder order = _power.GetOrderOf(_settler);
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
                _power.SwitchNext(order);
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
