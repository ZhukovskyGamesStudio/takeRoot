using System.Linq;
using AI.Node;
using UnityEngine;

public class Action_TryFindElectricitySource : BTNode {
    private readonly AI.Settler _settler;

    public Action_TryFindElectricitySource(AI.Settler settler) {
        _settler = settler;
    }

    public override BTNodeState Evaluate() {
        IChargingPlace previous = _settler.Data.targets.ElectricitySource;
        if (previous.Exists() && previous.User == _settler) {
            previous.User = null;
        }

        if (!TryFind(_settler, out IChargingPlace source, out Vector3 position)) {
            _settler.Data.targets.ElectricitySource = null;
            return _state = BTNodeState.Failure;
        }

        source.User = _settler;
        _settler.Data.targets.ElectricitySource = source;
        _settler.Data.curMovePos = position;
        return _state = BTNodeState.Success;
    }

    public static bool TryFind(AI.Settler settler, out IChargingPlace source, out Vector3 position) {
        Vector2 from = settler.transform.position;
        foreach (IChargingPlace place in ActiveObjects<IChargingPlace>.All.Where(p => p.IsWorthGoing && (p.User == null || p.User == settler)).OrderBy(p => Storeys.GetWalkDistance(from, p.Position))) {
            if (place.TryGetReachablePlace(settler, out position)) {
                source = place;
                return true;
            }
        }

        source = null;
        position = default;
        return false;
    }
}
