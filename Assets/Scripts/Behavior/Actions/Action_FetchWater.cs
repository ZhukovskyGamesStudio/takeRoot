using System;
using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    // Если у цели вода не течёт, сначала набрать дождя или снега на улице. Цели нет — и воды не нужно
    public class Action_FetchWater : BTNode {
        private const float ScoopTime = 3f;

        private readonly Settler _settler;
        private readonly Func<Component> _getTarget;
        private readonly IWaterSupplyService _supply;
        private Vector2Int? _cell;
        private Vector3 _back;
        private float? _readyTime;

        public Action_FetchWater(Settler settler, Func<Component> getTarget) {
            _settler = settler;
            _getTarget = getTarget;
            _supply = ServiceLocator.Container.Single<IWaterSupplyService>();
        }

        public override BTNodeState Evaluate() {
            Component target = _getTarget();
            if (target == null || _settler.Waterer.HasWater(target)) {
                return Finish(BTNodeState.Success);
            }

            if (_cell == null) {
                if (!_supply.TryFindOpenWater(_settler, out Vector2Int cell)) {
                    return Finish(BTNodeState.Failure);
                }

                _cell = cell;
                _back = _settler.Data.curMovePos;
            }

            // Дождь мог кончиться по дороге
            Vector2 place = _cell.Value;
            if (!_supply.HasOpenWater || !_settler.Mover.HasPath(place)) {
                return Finish(BTNodeState.Failure);
            }

            if (!_settler.Mover.IsAtPosition(place)) {
                _settler.Data.curMovePos = place;
                _settler.Mover.MoveTo(place);
                return _state = BTNodeState.Running;
            }

            if (_readyTime == null) {
                _readyTime = Time.time + _settler.GetWorkTime(ScoopTime);
                _settler.WorkerAnimator.PlaySearch();
            }

            if (Time.time < _readyTime) {
                return _state = BTNodeState.Running;
            }

            _settler.Waterer.Scoop();
            return Finish(BTNodeState.Success);
        }

        public override void Reset() {
            if (_readyTime != null) {
                _settler.StopInteract();
            }

            _cell = null;
            _readyTime = null;
        }

        private BTNodeState Finish(BTNodeState state) {
            if (_cell != null) {
                _settler.Data.curMovePos = _back;
            }

            Reset();
            return _state = state;
        }
    }
}
