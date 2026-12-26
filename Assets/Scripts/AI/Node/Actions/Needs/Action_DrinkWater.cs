using UnityEngine;
using AI.Node;

public class Action_DrinkWater : BTNode {
    private readonly AI.Settler _settler;

    public Action_DrinkWater(AI.Settler settler) {
        _settler = settler;
    }

    public override BTNodeState Evaluate() {
        var target = _settler.Data.targets.Cooler;
        if (!target.HasWater ||_settler.Data.needs.Value.SatietyData.HighSatiety) {
            _settler.StopInteract();
            _settler.Data.targets.Cooler = null;
            _settler.Data.needs.Value.SatietyData.isDrinking = false;
            return _state = BTNodeState.Success;
        }

        if (!_settler.Data.needs.Value.SatietyData.isDrinking) {
            _settler.Data.needs.Value.SatietyData.isDrinking = true;
            _settler.StartInteract(target);
        }

        _settler.Data.needs.Value.SatietyData.currentSatiety += _settler.Data.targets.Cooler.SatietyChange * Time.deltaTime;
        _settler.Data.targets.Cooler.DecreaseWater();
        return _state = BTNodeState.Running;
    }
}