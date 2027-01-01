using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    // Сметает грязь по одной ступени
    public class Action_CleanFilth : BTNode {
        private readonly Settler _settler;
        private readonly CleaningSearch _search;
        private readonly IFilthService _filth;
        private readonly float _cleanTime;
        private bool _isWorking;
        private float _left;

        public Action_CleanFilth(Settler settler, CleaningSearch search, IFilthService filth, float cleanTime) {
            _settler = settler;
            _search = search;
            _filth = filth;
            _cleanTime = cleanTime;
        }

        public override BTNodeState Evaluate() {
            if (!_search.IsActual(_settler)) {
                Stop();
                _search.Leave(_settler);
                return _state = BTNodeState.Success;
            }

            if (!_isWorking) {
                _isWorking = true;
                _left = _settler.GetWorkTime(_cleanTime);
                _settler.StartInteract(null);
            }

            _left -= Time.deltaTime;
            if (_left <= 0f) {
                _left = _settler.GetWorkTime(_cleanTime);
                _filth.Clean(_search.Get(_settler).Cell);
            }

            return _state = BTNodeState.Running;
        }

        public override void Reset() {
            Stop();
            _search.Leave(_settler);
        }

        private void Stop() {
            if (_isWorking) {
                _isWorking = false;
                _settler.StopInteract();
            }
        }
    }
}
