using GameResources;
using UnityEngine;

namespace AI.Node.Jobs {
	// Обыск оставляет россыпь кучек по одной штуке. Раз уж пришёл, строитель добирает соседние, а не ходит с одной доской через весь дом
	public class Action_GatherForBuilding : BTNode {
		private const float Radius = 14f;

		private readonly Settler _settler;
		private readonly IResourceManager _resources;
		private readonly Action_MoveToPos _move;

		public Action_GatherForBuilding(Settler settler, IResourceManager resources) {
			_settler = settler;
			_resources = resources;
			_move = new Action_MoveToPos(settler);
		}

		public override BTNodeState Evaluate() {
			Settler_TransportForBuilding data = _settler.Data.buildingTransport;
			if (data.buildingBlueprint == null) {
				return _state = BTNodeState.Failure;
			}

			while (true) {
				if (data.extraToPick == 0 && !TryReserveNext(data)) {
					return _state = Leave(data);
				}

				if (!data.HasSource) {
					ForgetExtra(data);
					continue;
				}

				BTNodeState moved = _move.Evaluate();
				if (moved == BTNodeState.Running) {
					return _state = BTNodeState.Running;
				}

				if (moved == BTNodeState.Failure) {
					data.resourceToHaul.Reserved -= data.extraToPick;
					ForgetExtra(data);
					return _state = Leave(data);
				}

				data.resourceToHaul.PickUp(data.extraToPick);
				data.resourceInHands.Amount += data.extraToPick;
				data.extraToPick = 0;
			}
		}

		private bool TryReserveNext(Settler_TransportForBuilding data) {
			int missing = data.buildingBlueprint.GetMissingAmount(data.reservedType);
			IResourceSource source = missing > 0 ? _resources.FindReachableResource(data.reservedType, _settler.Mover) : null;
			if (source?.GetPickUpPos(_settler.Mover) is not { } position || (position - _settler.transform.position).sqrMagnitude > Radius * Radius) {
				return false;
			}

			int amount = Mathf.Min(missing, source.Amount - source.Reserved);
			source.Reserved += amount;
			data.buildingBlueprint.ReservedRequiredResources[data.reservedType] += amount;
			data.resourceToHaul = source;
			data.amountToPick += amount;
			data.extraToPick = amount;
			_settler.Data.curMovePos = position;
			return true;
		}

		private static void ForgetExtra(Settler_TransportForBuilding data) {
			data.buildingBlueprint.ReservedRequiredResources[data.reservedType] -= data.extraToPick;
			data.amountToPick -= data.extraToPick;
			data.extraToPick = 0;
		}

		private BTNodeState Leave(Settler_TransportForBuilding data) {
			if (data.buildingBlueprint.GetReachablePos(_settler.Mover) is not { } position) {
				return BTNodeState.Failure;
			}

			_settler.Data.curMovePos = position;
			return BTNodeState.Success;
		}
	}
}
