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
        if (target == null) {
            if (_settler.Data.needs.Value.SatietyData.isDrinking) {
                _settler.Data.needs.Value.SatietyData.isDrinking = false;
                _settler.WakeUp();
            }

            return _state = BTNodeState.Failure;
        }

        if (!target.HasElectricity ||_settler.Data.needs.Value.SatietyData.HighSatiety) {
            _settler.WakeUp();
            _settler.Data.targets.ElectricitySource = null;
            target.DirectChargeCable.Disconnect();
            target.ConnectedSettler=null;
            _settler.Data.needs.Value.SatietyData.isDrinking = false;
            return _state = BTNodeState.Success;
        }

        if (!_settler.Data.needs.Value.SatietyData.isDrinking) {
            _settler.Data.needs.Value.SatietyData.isDrinking = true;
            _settler.Sleep();
            target.DirectChargeCable.Connect(_settler);
        }
        
        var energyTransferSpeed = _settler.Data.targets.ElectricitySource.DirectChargeSpeed * Time.deltaTime;
        _settler.Data.needs.Value.SatietyData.currentSatiety += energyTransferSpeed;
        _settler.Data.targets.ElectricitySource.DecreaseElectricity(energyTransferSpeed);
        return _state = BTNodeState.Running;
    }
}