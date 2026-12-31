using UnityEngine;

namespace AI.Node.Jobs {
	public class Action_Research : BTNode {
		// Игровой час — тридцать секунд
		private const float PartnerWait = 40f;

		private readonly Settler _settler;
		private float _aloneSince = -1f;

		public Action_Research(Settler settler) {
			_settler = settler;
		}
		public override BTNodeState Evaluate() {
			var data = _settler.Data;
			var researchStation = data.targets.ResearchStation;
			Race other = data.names.Race == Race.Plants ? Race.Robots : Race.Plants;
			if (!researchStation.IsAnotherOnPosition(other)) {
				_settler.Researcher.Cancel();
				return WaitPartner(researchStation, other);
			}

			_aloneSince = -1f;
			_settler.Researcher.Research(researchStation);
			return BTNodeState.Running;
		}

		private BTNodeState WaitPartner(ResearchStation station, Race other) {
			if (_aloneSince < 0f || station.GetResearcher(other) != null) {
				_aloneSince = Time.time;
			}

			if (Time.time - _aloneSince < PartnerWait) {
				return BTNodeState.Running;
			}

			_aloneSince = -1f;
			station.Abandon();
			return BTNodeState.Failure;
		}

		public override void Reset() {
			_aloneSince = -1f;
		}
	}
}
