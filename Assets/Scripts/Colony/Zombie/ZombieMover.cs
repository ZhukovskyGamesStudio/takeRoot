using System;
using System.Collections.Generic;
using System.Threading;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace AI {
	public class ZombieMover : MonoBehaviour, IZombieMover, IPathfinderUser {
		public float moveTime = 1f;
		public float gridSize = 1f;

		private List<Vector2> _path;

		[SerializeField]
		private bool RotateWhileMove = true;

		private IPathfindService _pathfinder;
		private IGridService _grid;
		private CancellationTokenSource _taskCts;

		private Vector2 position => new(transform.position.x, transform.position.y);
		private Vector2 Cell => new(Mathf.RoundToInt(transform.position.x), Mathf.RoundToInt(transform.position.y));
		public bool IsMoving { get; private set; }
		private Vector2 _targetPos;
		private ZombieAnimator _animator;
		private StairsClimber _climber;

		public void Init(ZombieAnimator animator) {
			_pathfinder = ServiceLocator.Container.Single<IPathfindService>();
			_grid = ServiceLocator.Container.Single<IGridService>();
			_animator = animator;
			_climber = new StairsClimber(transform);
		}

		public bool IsAtPosition(Vector2 target) {
			return position == target;
		}

		public bool HasPath(Vector2 target) {
			List<Vector2> path = _pathfinder.FindPath(position, target, this);
			return path != null && path.Count > 0;
		}

		public void MoveTo(Vector2 target) {
			if (IsMoving) return;
			if (_path == null || _targetPos != target || !CanFollowPath()) {
				_targetPos = target;
				_path = _pathfinder.FindPath(position, target, this);
			}
			
			if (_path == null) {
				return;
			}

			int indexOfNextStep = _path.IndexOf(Cell) + 1;
			if (indexOfNextStep == 0 || indexOfNextStep == _path.Count) {
				return;
			}

			Vector2 next = _path[indexOfNextStep];
			
			_taskCts = new CancellationTokenSource();
			DoMove(next, _taskCts.Token).Forget();
		}

		// Путь устарел, если зомби с него сдвинули или на следующей клетке что-то построили
		private bool CanFollowPath() {
			int current = _path.IndexOf(Cell);
			return current >= 0 && (current + 1 == _path.Count || !_grid.IsOccupiedPos(_path[current + 1]));
		}

		private async UniTaskVoid DoMove(Vector2 next, CancellationToken token) {
			IsMoving = true;
			_animator.PlayMove();
			Vector3 target3 = new(next.x, next.y);
			Vector3 diff = target3 - transform.localPosition;
			RotateToMoveDirection(diff);
			var elapsedTime = 0f;
			float duration = StairsClimber.GetDuration(position, next, moveTime);
			_climber.Begin(position, next);
			while (!token.IsCancellationRequested && elapsedTime < duration) {
				float t = elapsedTime / duration;
				if (!_climber.TryMove(t)) {
					transform.position = Vector3.Lerp(position, next, Mathf.SmoothStep(0f, 1f, t));
				}

				elapsedTime += Time.deltaTime;
				await UniTask.Yield();
			}
			_climber.End();
			transform.position = next;
			_animator.ResetToIdle();
			IsMoving = false;
		}

		private void RotateToMoveDirection(Vector3 diff) {
			if (!RotateWhileMove) {
				return;
			}

			if (diff.x < 0) {
				transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
			}

			if (diff.x > 0) {
				transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * -1, transform.localScale.y, transform.localScale.z);
			}
		}

		private void OnDrawGizmos() {
			if (_path == null) {
				return;
			}

			foreach (Vector2 pos in _path) {
				Gizmos.color = Color.red;
				Gizmos.DrawWireCube(pos, new Vector3(gridSize, gridSize));
			}
		}

		private void OnDestroy() {
			Cancel();
		}

		public void Cancel() {
			if (_taskCts != null && !_taskCts.IsCancellationRequested) {
				_taskCts.Cancel();
				_taskCts.Dispose();
				_taskCts = null;
				_animator.ResetToIdle();
				IsMoving = false;
			}
		}
	}
}