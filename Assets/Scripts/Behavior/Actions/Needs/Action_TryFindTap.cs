using System.Linq;
using UnityEngine;

namespace AI.Node.Jobs {
    // Пока в городе есть вода, растение без кулера не погибает рядом с раковиной: напьётся из-под крана, но без радости
    public class Action_TryFindTap : BTNode {
        private readonly Settler _settler;

        public Action_TryFindTap(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            if (!TryFind(_settler, out HouseTap tap, out Vector3 position)) {
                _settler.Data.targets.Tap = null;
                return _state = BTNodeState.Failure;
            }

            _settler.Data.targets.Tap = tap;
            _settler.Data.curMovePos = position;
            return _state = BTNodeState.Success;
        }

        public static bool TryFind(Settler settler, out HouseTap tap, out Vector3 position) {
            tap = null;
            position = default;
            if (!settler.Data.needs.Value.SatietyData.IsCritical) {
                return false;
            }

            Vector2 from = settler.transform.position;
            foreach (HouseTap candidate in ActiveObjects<HouseTap>.All.Where(t => t.HasWater).OrderBy(t => Storeys.GetWalkDistance(from, t.Valve.Place))) {
                foreach (Vector2Int cell in candidate.Valve.StandingCells) {
                    if (settler.Mover.HasPath(cell)) {
                        tap = candidate;
                        position = new Vector3(cell.x, cell.y);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
