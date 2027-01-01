using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FindCoolerToFill : BTNode {
        private readonly Settler _settler;

        public Action_FindCoolerToFill(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            foreach (Cooler cooler in ActiveObjects<Cooler>.All) {
                // Если игрок сам приказал полить, кулер займёт исполнитель приказа
                if (!cooler.LowWater || !_settler.Waterer.CanGetWater(cooler) || !cooler.IsFreeToFill || cooler.CommandTarget.Data.CurrentJob == JobType.Water ||
                    !_settler.TryGetReachablePlace(cooler, cooler.CommandTarget.InteractPosition.position, out Vector3 position)) {
                    continue;
                }

                cooler.Filler = _settler;
                _settler.Data.targets.CoolerToFill = cooler;
                _settler.Data.curMovePos = position;
                return _state = BTNodeState.Success;
            }

            return _state = BTNodeState.Failure;
        }
    }
}
