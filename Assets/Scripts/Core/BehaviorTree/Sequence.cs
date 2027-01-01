using System.Collections.Generic;

namespace AI.Node {
    public class Sequence : BTNode {
        private List<BTNode> _children = new(10);
        private int _currentChild = 0;

        public override BTNodeState Evaluate() {
            while (_currentChild < _children.Count) {
                BTNodeState result = _children[_currentChild].EvaluateWithDebug();

                if (result == BTNodeState.Failure) {
                    _currentChild = 0;
                    return _state = BTNodeState.Failure;
                }

                if (result == BTNodeState.Running) {
                    return _state = BTNodeState.Running;
                }

                _currentChild++;
            }

            _currentChild = 0;
            return _state = BTNodeState.Success;
        }

        public Sequence AddChild(BTNode child) {
            _children.Add(child);
            return this;
        }

        public override void Reset() {
            _currentChild = 0;
            foreach (BTNode child in _children) {
                child.Reset();
            }
        }

        protected void InsertChild(int index, BTNode child) {
            _children.Insert(index, child);
        }
    }
}