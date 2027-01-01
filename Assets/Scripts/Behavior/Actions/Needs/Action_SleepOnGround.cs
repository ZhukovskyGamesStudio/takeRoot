using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
    public class Action_SleepOnGround : BTNode {
        private readonly Settler _settler;
        private readonly MoodConfig _config;

        public Action_SleepOnGround(Settler settler) {
            _settler = settler;
            _config = ServiceLocator.Container.Single<IConfigsProvider>().Get<MoodConfig>();
        }

        public override BTNodeState Evaluate() {
            if (!_settler.Data.needs.Value.Energy.isSleeping) {
                _settler.Sleep();
                _settler.Data.needs.Value.Energy.energyChange = _config.SleepOnGround;
            }

            if (_settler.Data.needs.Value.Energy.IsRested) {
                _settler.Data.needs.Value.Energy.energyChange = _settler.Data.needs.Value.Energy.defaultEnergyChange;
                _settler.WakeUp();
                return _state = BTNodeState.Success;
            }

            return _state = BTNodeState.Running;
        }
    }
}