using UnityEngine;
using AI.Node;

public class Action_ConsumeElectricity : BTNode {
    private readonly AI.Settler _settler;

    public Action_ConsumeElectricity(AI.Settler settler) {
        _settler = settler;
    }

    public override BTNodeState Evaluate() {
        var target = _settler.Data.targets.ElectricitySource;
        // Постройку могли сломать, пока поселенец ею пользовался
        if (!target.Exists()) {
            if (_settler.Data.needs.Value.SatietyData.isDrinking) {
                _settler.Data.needs.Value.SatietyData.isDrinking = false;
                _settler.WakeUp();
            }

            return _state = BTNodeState.Failure;
        }

        if (!target.HasElectricity ||_settler.Data.needs.Value.SatietyData.HighSatiety) {
            _settler.WakeUp();
            _settler.Data.targets.ElectricitySource = null;
            target.Disconnect();
            target.User = null;
            _settler.Data.needs.Value.SatietyData.isDrinking = false;
            return _state = BTNodeState.Success;
        }

        if (!_settler.Data.needs.Value.SatietyData.isDrinking) {
            _settler.Data.needs.Value.SatietyData.isDrinking = true;
            _settler.Sleep();
            target.Connect(_settler);
        }
        
        var energyTransferSpeed = target.ChargeSpeed * Time.deltaTime;
        _settler.Data.needs.Value.SatietyData.currentSatiety += energyTransferSpeed;
        target.Spend(energyTransferSpeed);
        return _state = BTNodeState.Running;
    }
}