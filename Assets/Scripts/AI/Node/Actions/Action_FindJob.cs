using System.Linq;

namespace AI.Node.Jobs {
    public class Action_FindJob : BTNode {
        private Settler _settler;
        private readonly ICommandService _commands;

        public Action_FindJob(Settler settler, ICommandService commands) {
            _settler = settler;
            _commands = commands;
        }

        public override BTNodeState Evaluate() {
            CommandTarget obj = _commands.GetJob(CanDo);
            if (obj == null) {
                return _state = BTNodeState.Failure;
            }

            obj.Data.AssignedSettler = _settler;
            _settler.Data.currJob = obj.Data.CurrentJob;
            _settler.Data.currTarget = obj;
            return _state = BTNodeState.Success;
        }

        // Чужой или недоступный приказ не должен блокировать остальные. Перенос предметов делает Job_HaulToStorage
        private bool CanDo(CommandTarget target) {
            return target.Data.CurrentJob != JobType.Transport &&
                   target.Data.RacePlacedBy == _settler.Race &&
                   target.InteractPositions.Any(pos => _settler.Mover.HasPath(pos));
        }
    }
}