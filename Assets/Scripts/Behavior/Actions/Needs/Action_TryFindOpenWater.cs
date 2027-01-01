using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    // Ни кулера, ни крана: умирающий от жажды идёт за дождём или снегом под открытое небо
    public class Action_TryFindOpenWater : BTNode {
        private readonly Settler _settler;

        public Action_TryFindOpenWater(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            if (!TryFind(_settler, out Vector2Int cell)) {
                _settler.Data.targets.OpenWater = null;
                return _state = BTNodeState.Failure;
            }

            _settler.Data.targets.OpenWater = cell;
            _settler.Data.curMovePos = new Vector3(cell.x, cell.y);
            return _state = BTNodeState.Success;
        }

        public static bool TryFind(Settler settler, out Vector2Int cell) {
            cell = default;
            return settler.Data.needs.Value.SatietyData.IsCritical && ServiceLocator.Container.Single<IWaterSupplyService>().TryFindOpenWater(settler, out cell);
        }
    }
}
