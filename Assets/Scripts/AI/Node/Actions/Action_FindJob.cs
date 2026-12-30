using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    public class Action_FindJob : BTNode {
        // Полсотни свободных поселенцев не должны каждый кадр перебирать сотни приказов
        private const float RetryDelay = 0.5f;

        // Ради пары клеток не уступаем: спорили бы, кому ближе
        private const float NearEnough = 10f, MuchCloser = 0.5f;

        private Settler _settler;
        private readonly ICommandService _commands;
        private readonly IWorkPriorityService _priorities;
        private float _nextTry;

        public Action_FindJob(Settler settler, ICommandService commands) {
            _settler = settler;
            _commands = commands;
            _priorities = ServiceLocator.Container.Single<IWorkPriorityService>();
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextTry) {
                return _state = BTNodeState.Failure;
            }

            CommandTarget obj = _commands.GetNearestJob(_settler.transform.position, t => CanDo(_settler, t) && !HasCloserHelper(t));
            if (obj == null) {
                _nextTry = Time.time + RetryDelay * Random.Range(0.75f, 1.25f);
                return _state = BTNodeState.Failure;
            }

            obj.Data.AssignedSettler = _settler;
            _settler.Data.currJob = obj.Data.CurrentJob;
            _settler.Data.currTarget = obj;
            return _state = BTNodeState.Success;
        }

        // Рядом стоит свободный, а бежит через весь двор тот, кто первым заметил приказ
        private bool HasCloserHelper(CommandTarget target) {
            Vector2 place = target.transform.position;
            float distance = Vector2.Distance(_settler.transform.position, place);
            if (distance < NearEnough) {
                return false;
            }

            IReadOnlyList<Settler> all = ActiveObjects<Settler>.All;
            for (int i = 0; i < all.Count; i++) {
                Settler other = all[i];
                if (other != _settler && other.IsReady && other.Data.IsIdle && other.Race == _settler.Race && Vector2.Distance(other.transform.position, place) < distance * MuchCloser &&
                    _priorities.Get(other, WorkType.Orders) > 0 && CanDo(other, target)) {
                    return true;
                }
            }

            return false;
        }

        // Чужой или недоступный приказ не должен блокировать остальные. Перенос предметов делает Job_HaulToStorage
        public static bool CanDo(Settler settler, CommandTarget target) {
            return target.Data.CurrentJob != JobType.Transport &&
                   target.Data.RacePlacedBy == settler.Race &&
                   target.InteractPositions.Any(pos => settler.Mover.HasPath(pos));
        }
    }
}