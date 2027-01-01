using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FindFilth : BTNode {
        private readonly Settler _settler;
        private readonly CleaningSearch _search;
        private readonly bool _isOrdered;

        public Action_FindFilth(Settler settler, CleaningSearch search, bool isOrdered) {
            _settler = settler;
            _search = search;
            _isOrdered = isOrdered;
        }

        public override BTNodeState Evaluate() {
            CleaningTask task = _search.Take(_settler, _isOrdered);
            if (task == null) {
                return _state = BTNodeState.Failure;
            }

            _settler.Data.curMovePos = (Vector2)task.Place;
            return _state = BTNodeState.Success;
        }
    }
}
