using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
    public class Action_Water : BTNode {
        private readonly Settler _settler;

        public Action_Water(Settler settler) {
            _settler = settler;
        }

        public override BTNodeState Evaluate() {
            CommandTarget target = _settler.Data.currTarget;
            if (target.EnoughWater || !CanContinue(target)) {
                _settler.Waterer.Cancel();
                _settler.Data.currTarget.CancelJob();
                return _state = BTNodeState.Success;
            }

            // Принесённое кончилось: за новым идут заново
            if (!_settler.Waterer.HasWater(target)) {
                _settler.Waterer.Cancel();
                return _state = BTNodeState.Failure;
            }

            _settler.Waterer.Water(target);
            return _state = BTNodeState.Running;
        }

        // Под дождь, который жжёт, за водой не ходят, и приказ без неё не держат
        private bool CanContinue(CommandTarget target) => _settler.Waterer.HasWater(target) || ServiceLocator.Container.Single<IWaterSupplyService>().TryFindOpenWater(_settler, out _);
    }
}