using System.Linq;

namespace AI.Node.Jobs {
	public class Action_FindBuildingBlueprint : BTNode {
		private readonly Settler _settler;
		private readonly IBuildingService _buildingService;
		private readonly IResourceManager _resourceManager;

		public Action_FindBuildingBlueprint(Settler settler, IBuildingService buildingService, IResourceManager resourceManager) {
			_settler = settler;
			_buildingService = buildingService;
			_resourceManager = resourceManager;
		}

		public override BTNodeState Evaluate() {
			var buildingData = _settler.Data.buildingTransport;
			if (buildingData.buildingBlueprint != null) {
				return BTNodeState.Success;
			}
			BuildingBlueprint buildingBlueprint = _buildingService.GetBuildingBlueprintWithTransportJob(CanHaulTo);
			if (buildingBlueprint == null) {
				return BTNodeState.Failure;
			}
			buildingData.buildingBlueprint = buildingBlueprint;
			return BTNodeState.Success;
		}

		// Недоступный чертёж или чертёж без ресурсов не должен блокировать остальные в очереди
		private bool CanHaulTo(BuildingBlueprint blueprint) {
			return _settler.Data.tactical.CanWorkOn(blueprint) &&
			       blueprint.GetMissingResources().Any(type => _resourceManager.FindReachableResource(type, _settler.Mover) != null) &&
			       blueprint.GetReachablePos(_settler.Mover) != null;
		}
	}
}