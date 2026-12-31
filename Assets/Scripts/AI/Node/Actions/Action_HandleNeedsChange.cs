using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_HandleNeedsChange : BTNode {
        private Settler_EnergyData Energy => _settler.Data.needs.Value.Energy;
        private Settler_SatietyData Satiety => _settler.Data.needs.Value.SatietyData;
        private Settler_CareData Care => _settler.Data.needs.Value.CareData;

        private readonly Settler _settler;
        private readonly SettlerThirst _thirst = new();

        public Action_HandleNeedsChange(Settler settler) {
            _settler = settler;
        }

        private void HandleEnergy() {
            Energy.currentEnergy += Energy.energyChange;
        }

        private void HandleSatiety() {
            Satiety.currentSatiety += Satiety.satietyChange * _thirst.Get(_settler);
        }

        private void HandleCare() {
            Care.currentCare += Care.careChange;
        }

        public override BTNodeState Evaluate() {
            _settler.Data.needsUpdateTimer += Time.deltaTime * _settler.TimeRate;

            if (Settler.GlobalGodmode) return BTNodeState.Success;

            if (_settler.Data.needsUpdateTimer >= _settler.Data.needsUpdateCooldown) {
                _settler.Data.needsUpdateTimer = 0;

                HandleEnergy();
                HandleSatiety();
                HandleCare();

                Energy.currentEnergy = Mathf.Clamp(Energy.currentEnergy, 0, Energy.maxEnergy);
                Satiety.currentSatiety = Mathf.Clamp(Satiety.currentSatiety, 0, Satiety.maxSatiety);
                Care.currentCare = Mathf.Clamp(Care.currentCare, 0, Care.maxCare);
            }

            if (_settler.Data.needs.Value != null) {
                if (!AdminManager.IsFakeOnline) {
                    var v = _settler.Data.needs.Value;
                    _settler.UpdateNeedsClientRpc(v.Hp, v.Energy, v.SatietyData, v.CareData, v.StressData);
                }
            } else {
                Debug.Log("Needsvalue is null");
            }

            return _state = BTNodeState.Success;
        }
    }
}