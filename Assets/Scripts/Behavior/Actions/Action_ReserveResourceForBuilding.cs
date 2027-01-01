using System.Linq;
using GameResources;
using UnityEngine;

namespace AI.Node.Jobs {
	public class Action_ReserveResourceForBuilding : BTNode {
		private readonly Settler _settler;
		private readonly IResourceManager _resourceManager;

		public Action_ReserveResourceForBuilding(Settler settler, IResourceManager resourceManager) {
			_settler = settler;
			_resourceManager = resourceManager;
		}
		public override BTNodeState Evaluate() {
			var data = _settler.Data.buildingTransport;
			var blueprint = data.buildingBlueprint;
			if (data.resourceToHaul != null) {
				return BTNodeState.Success;
			}

			IResourceSource resourceOnGround = blueprint.GetMissingResources()
				.Select(missing => _resourceManager.FindReachableResource(missing, _settler.Mover, blueprint.GetMissingAmount(missing), blueprint.transform.position))
				.FirstOrDefault(resource => resource != null);
			if (resourceOnGround == null) {
				return BTNodeState.Failure;
			}

			ResourceType type = resourceOnGround.Type;
			int amountToReserve = Mathf.Min(blueprint.GetMissingAmount(type), resourceOnGround.Amount - resourceOnGround.Reserved);
			if (amountToReserve == 0) {
				return BTNodeState.Failure;
			}
			blueprint.ReservedRequiredResources[type] += amountToReserve;
			data.reservedType = type;
			data.amountToPick = amountToReserve;
			data.resourceToHaul = resourceOnGround;
			resourceOnGround.Reserved += amountToReserve;
			_settler.Data.curMovePos = resourceOnGround.GetPickUpPos(_settler.Mover)!.Value;
			return BTNodeState.Success;
		}
	}
}