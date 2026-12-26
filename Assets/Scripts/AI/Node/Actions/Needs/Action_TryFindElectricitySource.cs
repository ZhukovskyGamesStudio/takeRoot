
using AI.Node;
using UnityEngine;

public class Action_TryFindElectricitySource : BTNode {
    private readonly AI.Settler _settler;

    public Action_TryFindElectricitySource(AI.Settler settler) {
        _settler = settler;
    }

    public override BTNodeState Evaluate() {
        ElectricityLevel previous = _settler.Data.targets.ElectricitySource;
        if (previous != null && previous.ConnectedSettler == _settler) {
            previous.ConnectedSettler = null;
        }

        if (!TryFind(_settler, out ElectricityLevel source, out Vector3 position)) {
            _settler.Data.targets.ElectricitySource = null;
            return _state = BTNodeState.Failure;
        }

        source.ConnectedSettler = _settler;
        _settler.Data.targets.ElectricitySource = source;
        _settler.Data.curMovePos = position;
        return _state = BTNodeState.Success;
    }

    public static bool TryFind(AI.Settler settler, out ElectricityLevel source, out Vector3 position) {
        foreach (ElectricityLevel level in Object.FindObjectsByType<ElectricityLevel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            bool isFree = level.ConnectedSettler == null || level.ConnectedSettler == settler;
            if (level.CanDirectlyCharge && level.EnoughToDirectCharge && isFree &&
                settler.TryGetReachablePlace(level, level.DirectChargePos.position, out position)) {
                source = level;
                return true;
            }
        }

        source = null;
        position = default;
        return false;
    }
}
