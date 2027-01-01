using System.Collections.Generic;

namespace AI.Node {
    // Каждый раз проверяет детей с первого: важное прерывает начатое, а прерванное забывает, на чём остановилось
    public class PrioritySelector : BTNode {
        private readonly List<BTNode> _children = new();
        private BTNode _current;

        public PrioritySelector AddChild(BTNode child) {
            _children.Add(child);
            return this;
        }

        public override BTNodeState Evaluate() {
            foreach (BTNode child in _children) {
                BTNodeState result = child.EvaluateWithDebug();
                if (result == BTNodeState.Failure) {
                    continue;
                }

                if (_current != child) {
                    _current?.Reset();
                }

                _current = result == BTNodeState.Running ? child : null;
                return _state = result;
            }

            Reset();
            return _state = BTNodeState.Failure;
        }

        public override void Reset() {
            _current?.Reset();
            _current = null;
        }
    }
}
