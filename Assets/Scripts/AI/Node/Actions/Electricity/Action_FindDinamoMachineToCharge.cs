using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AI.Node.Jobs {
    public class Action_FindDinamoMachineToCharge : BTNode {
        private readonly Settler _settler;
        private readonly Func<DinamoMachine, bool> _condition;

        public Action_FindDinamoMachineToCharge(Settler settler) {
            _settler = settler;
            _condition = machine => machine.LowElectricity && machine.IsFree &&
                                    settler.TryGetReachablePlace(machine, machine.GetComponent<CommandTarget>().InteractPosition.position, out _);
        }

        public override BTNodeState Evaluate() {
            DinamoMachine dichargedDinamoMachine =
                ActiveObjects<DinamoMachine>.All.FirstOrDefault(_condition);
            if (dichargedDinamoMachine == null) {
                return _state = BTNodeState.Failure;
            }

            dichargedDinamoMachine.DinamoCharger = _settler.DinamoCharger;
            _settler.Data.targets.DinamoMachine = dichargedDinamoMachine;
            _settler.TryGetReachablePlace(dichargedDinamoMachine, dichargedDinamoMachine.GetComponent<CommandTarget>().InteractPosition.position, out Vector3 place);
            _settler.Data.curMovePos = place;
            return _state = BTNodeState.Success;
        }
    }
}