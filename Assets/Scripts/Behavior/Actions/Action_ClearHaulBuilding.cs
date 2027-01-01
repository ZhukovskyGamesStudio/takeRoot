namespace AI.Node.Jobs {
	public class Action_ClearHaulBuilding : BTNode {
		private readonly Settler _settler;
		private readonly IResourceManager _resourceManager;

		public Action_ClearHaulBuilding(Settler settler, IResourceManager resourceManager) {
			_settler = settler;
			_resourceManager = resourceManager;
		}
		public override BTNodeState Evaluate() {
			var transportData = _settler.Data.buildingTransport;
			if (transportData.resourceToHaul != null && transportData.resourceInHands.ResourceType == ResourceType.None) {
				transportData.resourceToHaul.Reserved -= transportData.amountToPick;
			} else if (transportData.extraToPick > 0 && transportData.HasSource) {
				transportData.resourceToHaul.Reserved -= transportData.extraToPick;
			}

			if (transportData.buildingBlueprint != null && transportData.amountToPick > 0) {
				transportData.buildingBlueprint.ReservedRequiredResources[transportData.reservedType] -= transportData.amountToPick;
			}
			if (transportData.resourceInHands.ResourceType != ResourceType.None) {
				_resourceManager.SpawnResource(
					(UnityEngine.Vector2)_settler.Mover.Cell, 
					transportData.resourceInHands.ResourceType,
					transportData.resourceInHands.Amount);
				_settler.ResourceCarrier.DropResource();
			}

			transportData.buildingBlueprint = null;
			transportData.resourceToHaul = null;
			transportData.resourceInHands = ResourceData.Empty;
			transportData.amountToPick = 0;
			transportData.extraToPick = 0;
			return BTNodeState.Failure;
		}
	}
}