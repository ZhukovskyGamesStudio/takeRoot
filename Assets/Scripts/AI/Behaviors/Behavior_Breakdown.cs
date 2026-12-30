using System.Collections.Generic;
using System.Linq;
using AI.Node;
using CodeBase.Services;
using UnityEngine;

namespace AI.Behaviors {
    // Нервный срыв. Растение закрывается в бутон, робот бродит и разбирает мебель, которая подвернулась
    public class Behavior_Breakdown : BTNode {
        private const int SmashRadius = 12, WanderRadius = 4, WanderTries = 6;
        private const float MinPause = 1f, MaxPause = 4f;

        private readonly Settler _settler;
        private readonly IGridService _grid;
        private bool _isStarted;
        private CommandTarget _victim;
        private Vector3? _way;
        private float _nextWanderTime;

        public Behavior_Breakdown(Settler settler) {
            _settler = settler;
            _grid = ServiceLocator.Container.Single<IGridService>();
        }

        public override BTNodeState Evaluate() {
            if (_settler.Data.Condition != SettlerCondition.Breakdown) {
                Reset();
                return _state = BTNodeState.Failure;
            }

            if (!_isStarted) {
                if (_settler.Mover.IsMoving) {
                    return _state = BTNodeState.Running;
                }

                Begin();
            }

            if (_settler.Race == Race.Robots && !TrySmash()) {
                Wander();
            }

            return _state = BTNodeState.Running;
        }

        private void Begin() {
            _isStarted = true;
            if (_settler.Race == Race.Plants) {
                _settler.WorkerAnimator.PlaySleep();
            } else {
                _victim = FindVictim();
            }
        }

        // Одной вещи на срыв хватит. Своё, построенное, робот не трогает, необысканное тоже: пропали бы находки
        private CommandTarget FindVictim() {
            Vector2 position = _settler.transform.position;
            IEnumerable<CommandTarget> near = _grid.Obstacles.Where(o => o != null && !o.IsWall && !o.BlocksView && ((Vector2)o.transform.position - position).sqrMagnitude < SmashRadius * SmashRadius)
                .OrderBy(o => ((Vector2)o.transform.position - position).sqrMagnitude).Select(o => o.GetComponent<CommandTarget>());
            return near.FirstOrDefault(t => t != null && !t.TryGetComponent(out IWorkplace _) && !t.TryGetComponent(out IChargingPlace _) && !t.TryGetComponent(out Storage _) &&
                                            !t.Data.HasJob && t.CanPerform(JobType.Destroy) && !t.NeedsSearchBefore(JobType.Destroy) && t.InteractPositions.Any(p => _settler.Mover.HasPath(p)));
        }

        private bool TrySmash() {
            if (_victim == null) {
                return false;
            }

            if (_victim.IsDead) {
                _settler.Destroyer.Cancel();
                CommandTarget broken = _victim;
                _victim = null;
                broken.Die();
                return false;
            }

            if (_settler.Mover.IsMoving) {
                return true;
            }

            List<Vector3> places = _victim.InteractPositions;
            if (places.Any(p => _settler.Mover.IsAtPosition(p))) {
                _settler.Destroyer.Hit(_victim);
                return true;
            }

            Vector3? place = places.Where(p => _settler.Mover.HasPath(p)).Select(p => (Vector3?)p).FirstOrDefault();
            if (place == null) {
                _victim = null;
                return false;
            }

            _settler.Mover.MoveTo(place.Value);
            return true;
        }

        private void Wander() {
            if (_way != null) {
                if (!_settler.Mover.IsAtPosition(_way.Value) && _settler.Mover.HasPath(_way.Value)) {
                    _settler.Mover.MoveTo(_way.Value);
                    return;
                }

                _way = null;
                _nextWanderTime = Time.time + Random.Range(MinPause, MaxPause);
            }

            for (int i = 0; i < WanderTries && _way == null && Time.time >= _nextWanderTime; i++) {
                Vector2 way = (Vector2)_settler.PosOnGrid + Vector2Int.RoundToInt(Random.insideUnitCircle * WanderRadius);
                if (!_grid.IsPlannedPos(way) && _settler.Mover.HasPath(way)) {
                    _way = way;
                }
            }
        }

        public override void Reset() {
            if (!_isStarted) {
                return;
            }

            _isStarted = false;
            _victim = null;
            _way = null;
            _settler.Destroyer.Cancel();
            _settler.WorkerAnimator.ResetToIdle();
        }
    }
}
