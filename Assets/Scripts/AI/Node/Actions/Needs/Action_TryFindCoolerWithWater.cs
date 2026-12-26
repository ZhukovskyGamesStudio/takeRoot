using AI.Node;
using UnityEngine;

public class Action_TryFindCoolerWithWater : BTNode {
    private readonly AI.Settler _settler;

    public Action_TryFindCoolerWithWater(AI.Settler settler) {
        _settler = settler;
    }

    public override BTNodeState Evaluate() {
        if (!TryFind(_settler, out Cooler cooler, out Vector3 position)) {
            _settler.Data.targets.Cooler = null;
            return _state = BTNodeState.Failure;
        }

        _settler.Data.targets.Cooler = cooler;
        _settler.Data.curMovePos = position;
        return _state = BTNodeState.Success;
    }

    public static bool TryFind(AI.Settler settler, out Cooler cooler, out Vector3 position) {
        foreach (Cooler candidate in Object.FindObjectsByType<Cooler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            if (candidate.HasWater && settler.TryGetReachablePlace(candidate, candidate.GetComponent<CommandTarget>().InteractPosition.position, out position)) {
                cooler = candidate;
                return true;
            }
        }

        cooler = null;
        position = default;
        return false;
    }
}
