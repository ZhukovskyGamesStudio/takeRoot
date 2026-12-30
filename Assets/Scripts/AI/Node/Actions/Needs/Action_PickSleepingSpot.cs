using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_PickSleepingSpot : BTNode {
        // Ради чуть лучшего места не стоит идти через весь двор
        private const float WorthWalking = 4f;

        private readonly Settler _settler;
        private readonly IComfortService _comfort;

        public Action_PickSleepingSpot(Settler settler, IComfortService comfort) {
            _settler = settler;
            _comfort = comfort;
        }

        public override BTNodeState Evaluate() {
            Vector2Int here = _settler.PosOnGrid;
            bool isFound = _comfort.TryFindPlace(_settler, out Vector2Int cell, out float score);
            Vector2Int spot = isFound && score > _comfort.GetScore(_settler, here) + WorthWalking ? cell : here;
            _settler.Data.curMovePos = new Vector3(spot.x, spot.y);
            return _state = BTNodeState.Success;
        }
    }
}
