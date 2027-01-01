using System.Linq;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FindJob : BTNode {
        // Полсотни свободных поселенцев не должны каждый кадр перебирать сотни приказов
        private const float RetryDelay = 0.5f, YieldTime = 1.5f;

        private Settler _settler;
        private readonly ICommandService _commands;
        private float _nextTry;
        private float? _yieldEnd;

        public Action_FindJob(Settler settler, ICommandService commands) {
            _settler = settler;
            _commands = commands;
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextTry) {
                return _state = BTNodeState.Failure;
            }

            CommandTarget obj = _commands.GetNearestJob(_settler.transform.position, t => CanDo(_settler, t));
            if (obj == null) {
                _nextTry = Time.time + RetryDelay * Random.Range(0.75f, 1.25f);
                return _state = BTNodeState.Failure;
            }

            if (ShouldYield(obj)) {
                _nextTry = Time.time + RetryDelay;
                return _state = BTNodeState.Failure;
            }

            _yieldEnd = null;
            obj.Data.AssignedSettler = _settler;
            _settler.Data.currJob = obj.Data.CurrentJob;
            _settler.Data.currTarget = obj;
            return _state = BTNodeState.Success;
        }

        // Приказ уступают тому, кто свободен и стоит ближе, иначе первым его берёт кто-то с другого конца дома.
        // Один раз и недолго: пока уступал каждый новый приказ заново, старые приказы ждали сутками, а поселенец носил вещи
        private bool ShouldYield(CommandTarget job) {
            if (Time.time >= _yieldEnd) {
                return false;
            }

            Vector3 place = job.transform.position;
            float distance = Storeys.GetWalkDistance(_settler.transform.position, place);
            bool isCloserFree = ActiveObjects<Settler>.All.Any(s => s != _settler && s.Race == _settler.Race && IsFree(s.Data) &&
                Storeys.GetWalkDistance(s.transform.position, place) < distance && job.InteractPositions.Any(pos => s.Mover.HasPath(pos)));
            if (isCloserFree) {
                _yieldEnd ??= Time.time + YieldTime;
            }

            return isCloserFree;
        }

        private static bool IsFree(SettlerData data) {
            return !data.Dead && data.currJob == JobType.None && !data.needs.Value.Energy.isSleeping && data.buildingTransport.buildingBlueprint == null && data.storageTransport.storage == null;
        }

        // Чужой или недоступный приказ не должен блокировать остальные. Перенос предметов делает Job_HaulToStorage
        public static bool CanDo(Settler settler, CommandTarget target) {
            return target.Data.CurrentJob != JobType.Transport &&
                   target.Data.RacePlacedBy == settler.Race &&
                   target.InteractPositions.Any(pos => settler.Mover.HasPath(pos));
        }
    }
}