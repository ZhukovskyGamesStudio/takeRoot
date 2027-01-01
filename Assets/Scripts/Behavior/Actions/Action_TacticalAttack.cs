using UnityEngine;

namespace AI.Node.Jobs {
	// Подходит к цели и бьёт, пока она рядом. Ушла — идёт следом
	public class Action_TacticalAttack : BTNode {
		private const float Reach = 2.5f;

		private readonly Settler _settler;

		public Action_TacticalAttack(Settler settler) {
			_settler = settler;
		}

		public override BTNodeState Evaluate() {
			AttackTarget target = _settler.Data.tactical.Target;
			if (Vector2.Distance(target.Position, _settler.transform.position) <= Reach) {
				_settler.Mover.Stop();
				_settler.Attacker.Attack(target);
				return BTNodeState.Running;
			}

			Vector3 place = new(Mathf.Round(target.Position.x), Mathf.Round(target.Position.y));
			if (!_settler.Mover.HasPath(place)) {
				_settler.Data.tactical.Target = null;
				return BTNodeState.Failure;
			}

			_settler.Mover.MoveTo(place);
			return BTNodeState.Running;
		}
	}
}
