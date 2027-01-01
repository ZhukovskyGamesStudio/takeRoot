using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
    public class Action_Sleep : BTNode {
        private readonly Settler _settler;
        private readonly MoodConfig _config;

        public Action_Sleep(Settler settler) {
            _settler = settler;
            _config = ServiceLocator.Container.Single<IConfigsProvider>().Get<MoodConfig>();
        }

        public override BTNodeState Evaluate() {
            if (!_settler.Data.needs.Value.Energy.isSleeping) {
                _settler.TeleportToPos(_settler.Data.targets.Bed.SleepPos.position);
                _settler.Data.needs.Value.Energy.isSleeping = true;
                _settler.Data.needs.Value.Energy.energyChange = _config.SleepOnBed;
                _settler.Sleep();
            }

            if (_settler.Data.needs.Value.Energy.IsRested) {
                _settler.Data.needs.Value.Energy.energyChange = _settler.Data.needs.Value.Energy.defaultEnergyChange;
                _settler.TeleportToPos(_settler.Data.targets.Bed.NearPos.position) ;
                _settler.WakeUp();
                _settler.Data.targets.Bed.ReleaseBed();
                return _state = BTNodeState.Success;
            }

            return _state = BTNodeState.Running;
        }
    }
}