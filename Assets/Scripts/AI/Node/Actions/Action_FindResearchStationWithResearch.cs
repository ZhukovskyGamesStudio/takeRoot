using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
	public class Action_FindResearchStationWithResearch : BTNode{
		private readonly Settler _settler;
		private readonly IResearchService _researches;
		private readonly IWorkPriorityService _priorities;
		private readonly bool _onlyJoin;

		public Action_FindResearchStationWithResearch(Settler settler, IResearchService researches, bool onlyJoin = false) {
			_settler = settler;
			_researches = researches;
			_onlyJoin = onlyJoin;
			_priorities = ServiceLocator.Container.Single<IWorkPriorityService>();
		}
		public override BTNodeState Evaluate() {
			var data = _settler.Data;
			ResearchStation researchStation = _researches.GetResearchStationWithResearch(data.names.Race);
			if (researchStation == null) {
				return BTNodeState.Failure;
			}

			Race other = data.names.Race == Race.Plants ? Race.Robots : Race.Plants;
			bool isAwaited = researchStation.GetResearcher(other) != null;
			if (_onlyJoin && (!isAwaited || _priorities.Get(_settler, WorkType.Research) == 0)) {
				return BTNodeState.Failure;
			}

			// Напарника только что не дождались: пока все заняты, стоять у стола незачем
			if (!isAwaited && researchStation.IsAbandoned) {
				return BTNodeState.Failure;
			}

			if (data.names.Race == Race.Plants) {
				researchStation.plantResearcher = _settler;
				data.curMovePos = researchStation.plantInteractPosition.position;
			}
			else if (data.names.Race == Race.Robots){
				researchStation.robotResearcher = _settler;
				data.curMovePos = researchStation.robotInteractPosition.position;
			}
			data.targets.ResearchStation = researchStation;
			return BTNodeState.Success;
		}
	}
}
