using System;
using UnityEngine;

namespace AI {
	[Serializable]
	public class Settler_Tactical {
		public bool IsTactical;
		public Vector3 TacticalMovePos;
		public bool HasTacticalMovePos;
		public AttackTarget Target;

		[NonSerialized]
		public BuildingBlueprint Blueprint;
		[NonSerialized]
		public TacticalWork Work;

		// Под прямым управлением поселенец строит только то, что ему указали
		public bool CanWorkOn(BuildingBlueprint blueprint) {
			return IsTactical ? Blueprint == blueprint : !blueprint.IsOrdered;
		}

		public void ClearOrders() {
			HasTacticalMovePos = false;
			Target = null;
			Blueprint = null;
			Work = TacticalWork.None;
		}
	}

	public enum TacticalWork {
		None,
		Research,
		Craft
	}
}