using AI.Node;
using UnityEngine;

namespace AI.Behaviors {
    // Гость идёт, куда его ведёт GuestService, и ждёт там
    public class Behavior_Visit : BTNode {
        private readonly Settler _settler;

        public Behavior_Visit(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            if (_settler.VisitPlace is { } place && !_settler.Mover.IsAtPosition(place)) {
                _settler.Mover.MoveTo(place);
            }

            return _state = BTNodeState.Running;
        }
    }
}
