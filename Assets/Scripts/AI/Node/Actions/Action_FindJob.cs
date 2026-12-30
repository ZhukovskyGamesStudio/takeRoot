using System.Linq;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FindJob : BTNode {
        // Полсотни свободных поселенцев не должны каждый кадр перебирать сотни приказов
        private const float RetryDelay = 0.5f;

        private Settler _settler;
        private readonly ICommandService _commands;
        private float _nextTry;

        public Action_FindJob(Settler settler, ICommandService commands) {
            _settler = settler;
            _commands = commands;
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextTry) {
                return _state = BTNodeState.Failure;
            }

            CommandTarget obj = _commands.GetNearestJob(_settler.transform.position, CanDo);
            if (obj == null) {
                _nextTry = Time.time + RetryDelay * Random.Range(0.75f, 1.25f);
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